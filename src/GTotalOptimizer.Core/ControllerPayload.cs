using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GTotalOptimizer.Core;

// Independently owned optional game payload, outside profiler install/restore.
// Preserve a whole existing owner, including mutable settings.
internal sealed class ControllerPayload
{
    internal const string ArchivePath = "G-Controller.zip";
    internal const string OwnerDirectory = "red4ext/plugins/G-Controller";
    internal const string DllPath = OwnerDirectory + "/G-Controller.dll";
    internal const string IniPath = OwnerDirectory + "/G-Controller.ini";
    private readonly Dictionary<string, byte[]> files;
    private ControllerPayload(Dictionary<string, byte[]> files) => this.files = files;

    internal static bool IsPath(string path) =>
        path.Equals(DllPath, StringComparison.OrdinalIgnoreCase) ||
        path.Equals(IniPath, StringComparison.OrdinalIgnoreCase);

    internal static ControllerPayload? Load(string package)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(package, "components", "manifest.json")));
        return Read(package, manifest.RootElement);
    }

    internal static ControllerPayload? Read(string package, JsonElement manifest)
    {
        string path = Path.Combine(package, ArchivePath);
        if (!manifest.TryGetProperty("controllerPayload", out var meta))
        {
            if (File.Exists(path)) throw new InvalidDataException("Unmanifested G-Controller archive.");
            return null;
        }
        var source = meta.GetProperty("sourceCommit").GetString();
        if (manifest.GetProperty("targetGame").GetString() != "2.5" ||
            meta.GetProperty("path").GetString() != ArchivePath ||
            meta.GetProperty("runtimeValidated").ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            source is not { Length: 40 } || !source.All(Uri.IsHexDigit) ||
            meta.GetProperty("ciRun").GetInt64() <= 0 ||
            meta.GetProperty("sdkCommit").GetString() != "0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e")
            throw new InvalidDataException("G-Controller package identity invalid.");
        var info = new FileInfo(path);
        if (!info.Exists || info.Length is < 1 or > 4 * 1024 * 1024 ||
            (info.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("G-Controller archive missing or invalid.");
        byte[] zip = File.ReadAllBytes(path);
        RequireHash(zip, meta.GetProperty("sha256").GetString());
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName is not (DllPath or IniPath) ||
                entry.Length is < 1 or > 4 * 1024 * 1024 ||
                (entry.FullName == IniPath && entry.Length > 512) ||
                files.ContainsKey(entry.FullName))
                throw new InvalidDataException("G-Controller archive contains unsafe or duplicate paths.");
            using var input = entry.Open();
            using var buffer = new MemoryStream((int)entry.Length);
            input.CopyTo(buffer);
            if (buffer.Length != entry.Length) throw new InvalidDataException("G-Controller entry length mismatch.");
            files.Add(entry.FullName, buffer.ToArray());
        }
        if (files.Count != 2 || !files.TryGetValue(DllPath, out var dll) ||
            !files.TryGetValue(IniPath, out var ini) || dll.Length < 1024 ||
            dll[0] != (byte)'M' || dll[1] != (byte)'Z' ||
            Encoding.ASCII.GetString(ini).Replace("\r\n", "\n").Trim() != "[Controller]\nKeepEnabled=0")
            throw new InvalidDataException("Incomplete G-Controller game payload.");
        RequireHash(dll, meta.GetProperty("dllSha256").GetString());
        return new ControllerPayload(files);
    }

    private static void RequireHash(byte[] bytes, string? expected)
    {
        if (expected is not { Length: 64 } || !expected.All(Uri.IsHexDigit) ||
            !Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("G-Controller payload SHA256 mismatch.");
    }

    private static bool Missing(string path)
    {
        try { _ = File.GetAttributes(path); return false; }
        catch (FileNotFoundException) { return true; }
        catch (DirectoryNotFoundException) { return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool OwnerMissing(string root)
    {
        if (!Directory.Exists(root) || !Missing(Path.Combine(root, OwnerDirectory))) return false;
        string plugins = Path.Combine(root, "red4ext", "plugins");
        if (!Directory.Exists(plugins)) return true;
        try
        {
            return !Directory.EnumerateFiles(plugins, "G-Controller.dll", new EnumerationOptions
            {
                RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            }).Any();
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    internal bool CanStage(string physical, string effective) =>
        OwnerMissing(physical) &&
        (string.Equals(physical, effective, StringComparison.OrdinalIgnoreCase) || OwnerMissing(effective));

    internal void Stage(string physical, string effective, string overlay, Dictionary<string, string> owners)
    {
        if (!CanStage(physical, effective))
            throw new InvalidDataException("G-Controller owner changed; existing files preserved.");
        foreach (var (relative, bytes) in files)
        {
            var target = Path.Combine(overlay, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            stream.Write(bytes);
            owners.Add(relative, "G-Controller");
        }
    }
}
