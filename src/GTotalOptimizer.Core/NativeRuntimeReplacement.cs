using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace GTotalOptimizer.Core;

// A verified installed-vs-bundled identity difference, NOT a version ordering.
// CET still owns the native DLL and compiled locations pair that it emits.
// The effective game root is the MO2 winner projection when applicable.
internal sealed record NativeRuntimeReplacement(
    string DllPath, string LocationsPath, string InstalledDllSha256,
    string InstalledLocationsSha256, string BundledDllSha256)
{
    private const string BundlePrefix = "components/cet-resolver/app/runtime/native/";

    private static string Local(string root, string relative) =>
        Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

    private static string HashRegular(string root, string relative)
    {
        string path = Local(root, relative);
        string boundary = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        for (string? current = Path.GetFullPath(path);
             current is not null && !string.Equals(current, boundary, StringComparison.OrdinalIgnoreCase);
             current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("GCO_NATIVE_UPDATE_LINKED_FILE: " + relative);
        }
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static void RequireNoConflict(string game, string dll)
    {
        var opposite = dll == CombinedPassOutputInspector.NativeDll
            ? CombinedPassOutputInspector.LegacyNativeDll
            : CombinedPassOutputInspector.NativeDll;
        var swapped = dll == CombinedPassOutputInspector.NativeDll
            ? "red4ext/plugins/G-NativeRuntime/GCETStaticLocations.dll"
            : "red4ext/plugins/G-CET-StaticLocations/G-Engine.dll";
        if (File.Exists(Local(game, opposite)) || File.Exists(Local(game, swapped)))
            throw new InvalidDataException("GCO_NATIVE_UPDATE_CONFLICTING_INSTALLED_RUNTIME");
    }

    internal static NativeRuntimeReplacement? Inspect(string package, string game)
    {
        // This is a replacement of an installed, complete owner pair, not
        // an automatic first installation, migration or partial repair.
        var modern = CombinedPassOutputInspector.NativeDll;
        var legacy = CombinedPassOutputInspector.LegacyNativeDll;
        bool modernBundle = File.Exists(Local(package, BundlePrefix + "G-Engine.dll"));
        bool legacyBundle = File.Exists(Local(package, BundlePrefix + "GCETStaticLocations.dll"));
        if (modernBundle && legacyBundle)
            throw new InvalidDataException("GCO_NATIVE_UPDATE_AMBIGUOUS_BUNDLE");
        if (!modernBundle && !legacyBundle) return null;
        string dll = modernBundle ? modern : legacy;
        string locations = modernBundle ? CombinedPassOutputInspector.NativeManifest
            : CombinedPassOutputInspector.LegacyNativeManifest;
        if (!File.Exists(Local(game, dll)) || !File.Exists(Local(game, locations)))
            return null;
        RequireNoConflict(game, dll);
        string bundled = BundlePrefix + Path.GetFileName(dll);
        using var document = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(package, "components", "manifest.json")));
        var tools = document.RootElement.GetProperty("analysisTools");
        if (tools.ValueKind != JsonValueKind.Array || tools.GetArrayLength() != 1)
            throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");
        var owner = tools[0];
        if (owner.GetProperty("id").GetString() != "cet-resolver")
            throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");
        string? expected = owner.GetProperty("nativeSha256").GetString();
        var assets = owner.GetProperty("files").EnumerateArray().Where(item =>
            string.Equals(item.GetProperty("path").GetString(), bundled,
                StringComparison.OrdinalIgnoreCase)).ToArray();
        if (expected?.Length != 64 || !expected.All(Uri.IsHexDigit) ||
            assets.Length != 1 ||
            !string.Equals(assets[0].GetProperty("sha256").GetString(), expected,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(HashRegular(package, bundled), expected,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");

        string installed = HashRegular(game, dll);
        if (installed.Equals(expected, StringComparison.OrdinalIgnoreCase))
            return null;
        return new(dll, locations, installed, HashRegular(game, locations),
            expected.ToLowerInvariant());
    }

    internal void VerifyOwnerArchive(string zipPath)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        var native = archive.Entries.Where(entry =>
            CombinedPassOutputInspector.IsNativeRuntimePath(entry.FullName)).ToArray();
        CombinedPassOutputInspector.VerifyNativePair(native.Select(e => e.FullName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase));
        var dll = native.SingleOrDefault(e => e.FullName.Equals(DllPath,
            StringComparison.OrdinalIgnoreCase));
        var locations = native.SingleOrDefault(e => e.FullName.Equals(LocationsPath,
            StringComparison.OrdinalIgnoreCase));
        if (native.Length != 2 || dll is null || locations is null || locations.Length == 0)
            throw new InvalidDataException("GCO_NATIVE_UPDATE_OWNER_PAIR_MISSING");
        using var stream = dll.Open();
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(BundledDllSha256,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("GCO_NATIVE_UPDATE_OWNER_DLL_MISMATCH");
    }

    internal void VerifyCurrent(string game)
    {
        RequireNoConflict(game, DllPath);
        if (HashRegular(game, DllPath) != InstalledDllSha256 ||
            HashRegular(game, LocationsPath) != InstalledLocationsSha256)
            throw new InvalidDataException("GCO_NATIVE_UPDATE_INSTALLED_PAIR_CHANGED");
    }
}
