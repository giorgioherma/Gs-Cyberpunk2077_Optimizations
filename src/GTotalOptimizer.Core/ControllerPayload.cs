using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GTotalOptimizer.Core;

// Independently owned game payload, outside profiler install/restore.
// Automatically stage a new compatible owner; the choice is its initial state.
// Preserve a whole existing owner, including mutable settings.
internal sealed class ControllerPayload
{
    internal const string BundlePrefix = "components/cet-resolver/app/runtime/native/";
    internal const string BundledDll = BundlePrefix + "G-Controller.dll";
    internal const string BundledIni = BundlePrefix + "G-Controller.ini";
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
        if (File.Exists(Path.Combine(package, "G-Controller.zip")))
            throw new InvalidDataException("Obsolete root controller archive; extract the complete GCO package into an empty folder.");
        if (!manifest.TryGetProperty("controllerPayload", out var meta))
        {
            if (!Missing(Path.Combine(package, BundledDll)) || !Missing(Path.Combine(package, BundledIni)))
                throw new InvalidDataException("Unmanifested G-Controller files.");
            return null;
        }
        var source = meta.GetProperty("sourceCommit").GetString();
        if (manifest.GetProperty("targetGame").GetString() != "2.5" ||
            meta.GetProperty("dllPath").GetString() != BundledDll ||
            meta.GetProperty("iniPath").GetString() != BundledIni ||
            meta.GetProperty("runtimeValidated").ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            source is not { Length: 40 } || !source.All(Uri.IsHexDigit) ||
            meta.GetProperty("ciRun").GetInt64() <= 0 ||
            meta.GetProperty("sdkCommit").GetString() != "0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e")
            throw new InvalidDataException("G-Controller package identity invalid.");

        var tools = manifest.GetProperty("analysisTools");
        if (tools.ValueKind != JsonValueKind.Array || tools.GetArrayLength() != 1 ||
            tools[0].GetProperty("id").GetString() != "cet-resolver")
            throw new InvalidDataException("G-Controller resolver component inventory missing.");
        var assets = tools[0].GetProperty("files").EnumerateArray().ToArray();
        byte[] ReadAsset(string relative, string hashKey, int maximum)
        {
            string? expected = meta.GetProperty(hashKey).GetString();
            var matches = assets.Where(item =>
                string.Equals(item.GetProperty("path").GetString(), relative, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1 || matches[0].GetProperty("path").GetString() != relative ||
                !string.Equals(matches[0].GetProperty("sha256").GetString(), expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("G-Controller component asset identity mismatch: " + relative);
            string full = Path.GetFullPath(Path.Combine(package, relative));
            string boundary = Path.GetFullPath(package).TrimEnd(Path.DirectorySeparatorChar);
            for (string? p = full; p is not null &&
                 !p.Equals(boundary, StringComparison.OrdinalIgnoreCase); p = Path.GetDirectoryName(p))
            {
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked G-Controller component asset: " + relative);
            }
            var info = new FileInfo(full);
            if (!info.Exists || info.Length < 1 || info.Length > maximum)
                throw new InvalidDataException("G-Controller component asset missing or invalid: " + relative);
            byte[] data = File.ReadAllBytes(full);
            RequireHash(data, expected);
            return data;
        }

        byte[] dll = ReadAsset(BundledDll, "dllSha256", 4 * 1024 * 1024);
        byte[] ini = ReadAsset(BundledIni, "iniSha256", 512);
        if (dll.Length < 1024 || dll[0] != (byte)'M' || dll[1] != (byte)'Z' ||
            Encoding.ASCII.GetString(ini).Replace("\r\n", "\n").Trim() != "[Controller]\nStartEnabled=0")
            throw new InvalidDataException("Invalid G-Controller component payload.");
        return new ControllerPayload(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [DllPath] = dll, [IniPath] = ini
        });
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

    internal void Stage(string physical, string effective, string overlay, Dictionary<string, string> owners,
        bool startEnabled = false)
    {
        if (!CanStage(physical, effective))
            throw new InvalidDataException("G-Controller owner changed; existing files preserved.");
        foreach (var (relative, bytes) in files)
        {
            var target = Path.Combine(overlay, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            // The immutable verified template remains unchanged. Only the
            // explicitly selected startup setting is generated in the overlay.
            stream.Write(startEnabled && relative == IniPath
                ? Encoding.ASCII.GetBytes("[Controller]\r\nStartEnabled=1\r\n") : bytes);
            owners.Add(relative, "G-Controller");
        }
    }
}
