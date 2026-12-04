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

    // The target-bound package may carry a compiled development candidate
    // without claiming live game validation. Verify the actual native bytes
    // even on a first install (no existing runtime to replace).
    internal static string? VerifyCp25Bundle(string package, JsonElement manifest)
    {
        const string failure = "GCO_CP25_NATIVE_ADMISSION_INVALID";
        if (manifest.GetProperty("schemaVersion").GetInt32() != 3 ||
            manifest.GetProperty("targetGame").GetString() != "2.5")
            throw new InvalidDataException(failure + ": wrong target");
        var tools = manifest.GetProperty("analysisTools");
        if (tools.ValueKind != JsonValueKind.Array || tools.GetArrayLength() != 1)
            throw new InvalidDataException(failure + ": resolver inventory");
        var owner = tools[0];
        if (owner.GetProperty("id").GetString() != "cet-resolver" ||
            owner.GetProperty("nativeTargetGame").GetString() != "2.5" ||
            owner.GetProperty("nativeRuntimeValidated").ValueKind != JsonValueKind.False ||
            owner.GetProperty("privateDispatchAdmission").GetString() != "refused" ||
            string.IsNullOrWhiteSpace(owner.GetProperty("privateDispatchEvidence").GetString()) ||
            string.IsNullOrWhiteSpace(owner.GetProperty("nativeAdmissionEvidence").GetString()))
            throw new InvalidDataException(failure + ": native scope or evidence");
        var mode = owner.GetProperty("nativeAdmission").GetString();
        var directory = Local(package, BundlePrefix);
        // The separate controller owner may share the directory, but may
        // never count as G-Engine or allow an unverified second DLL.
        var controller = ControllerPayload.Read(package, manifest);
        var controllerFull = Path.GetFullPath(Local(package, ControllerPayload.BundledDll));
        var files = Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(x => x.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                    !(controller is not null &&
                      string.Equals(Path.GetFullPath(x), controllerFull, StringComparison.OrdinalIgnoreCase))).ToArray()
            : Array.Empty<string>();
        var assets = owner.GetProperty("files").EnumerateArray().Where(item =>
            (item.GetProperty("path").GetString() ?? "").StartsWith(BundlePrefix, StringComparison.OrdinalIgnoreCase) &&
            (item.GetProperty("path").GetString() ?? "").EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
            !(controller is not null && item.GetProperty("path").GetString() == ControllerPayload.BundledDll)).ToArray();
        if (mode == "refused")
        {
            if (files.Length != 0 || assets.Length != 0 ||
                owner.GetProperty("nativeSha256").ValueKind != JsonValueKind.Null)
                throw new InvalidDataException(failure + ": refused native payload present");
            return null;
        }
        if (mode != "admitted" || files.Length != 1 || assets.Length != 1 ||
            owner.GetProperty("nativeDeploymentPath").GetString() != CombinedPassOutputInspector.NativeDll ||
            owner.GetProperty("nativeManifestPath").GetString() != CombinedPassOutputInspector.NativeManifest ||
            owner.GetProperty("nativeOwnerCiRun").GetInt64() <= 0 ||
            owner.GetProperty("nativeOwnerArtifactId").GetInt64() <= 0)
            throw new InvalidDataException(failure + ": missing or ambiguous admitted runtime");
        var source = owner.GetProperty("nativeSourceCommit").GetString();
        var expected = owner.GetProperty("nativeSha256").GetString();
        var relative = BundlePrefix + "G-Engine.dll";
        if (source?.Length != 40 || !source.All(Uri.IsHexDigit) ||
            expected?.Length != 64 || !expected.All(Uri.IsHexDigit) ||
            !string.Equals(Path.GetFullPath(files[0]), Path.GetFullPath(Local(package, relative)), StringComparison.OrdinalIgnoreCase) ||
            assets[0].GetProperty("path").GetString() != relative ||
            !string.Equals(assets[0].GetProperty("sha256").GetString(), expected, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(HashRegular(package, relative), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(failure + ": native producer or payload mismatch");
        return expected.ToLowerInvariant();
    }

    internal static NativeRuntimeReplacement? Inspect(string package, string game)
    {
        // Check CP2.5 even when an installed native pair does not yet exist.
        string? cp25Hash = null;
        bool cp25 = false;
        var manifestPath = Path.Combine(package, "components", "manifest.json");
        if (File.Exists(manifestPath))
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = manifest.RootElement;
            cp25 = root.TryGetProperty("targetGame", out var target) && target.GetString() == "2.5" ||
                   root.TryGetProperty("schemaVersion", out var schema) && schema.GetInt32() == 3;
            if (cp25) cp25Hash = VerifyCp25Bundle(package, root);
        }
        if (cp25 && cp25Hash is null) return null;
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
        string? expected = cp25Hash;
        if (!cp25)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var tools = document.RootElement.GetProperty("analysisTools");
            if (tools.ValueKind != JsonValueKind.Array || tools.GetArrayLength() != 1)
                throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");
            var owner = tools[0];
            if (owner.GetProperty("id").GetString() != "cet-resolver")
                throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");
            expected = owner.GetProperty("nativeSha256").GetString();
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
        }
        if (expected is null) throw new InvalidDataException("GCO_NATIVE_UPDATE_UNVERIFIED_BUNDLE");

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
