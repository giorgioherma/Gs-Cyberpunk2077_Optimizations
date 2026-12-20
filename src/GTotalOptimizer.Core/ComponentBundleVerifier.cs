using System.Security.Cryptography;
using System.Text.Json;

namespace GTotalOptimizer.Core;

public sealed record VerifiedBundle(bool Ready, string Detail, string? CetExecutable = null,
    string? GrspExecutable = null)
{
    public FrameworkTarget Target { get; init; } = FrameworkTarget.Cyberpunk231;
    public string? ManifestSha256 { get; init; }
}

public static class ComponentBundleVerifier
{
    internal const string CetPayload = "components/cet/payload/cyber_engine_tweaks.PROFILER.dll";
    internal const string GrspPayload = "components/grsp/payload/G-REDscript-Profiler.dll";
    internal const string CetManifest = "components/cet/MANIFEST.json";
    internal const string GrspManifest = "components/grsp/MANIFEST.json";

    private static bool IsHex(string? value, int length) =>
        value?.Length == length && value.All(Uri.IsHexDigit);

    private static bool EqualHash(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static FrameworkTarget ReadTarget(JsonElement root)
    {
        int schema = root.GetProperty("schemaVersion").GetInt32();
        string? declared = root.TryGetProperty("targetGame", out var target) ? target.GetString() : null;
        if (schema == 2 && declared is (null or "2.31")) return FrameworkTarget.Cyberpunk231;
        if (schema != 3 || declared != "2.5")
            throw new InvalidDataException("Component manifest schema or target invalid.");
        var profile = FrameworkPreflight.ProfileFor(FrameworkTarget.Cyberpunk25);
        var f = root.GetProperty("frameworks");
        if (f.GetProperty("gameFileVersion").GetString() != profile.GameFileVersion ||
            !EqualHash(f.GetProperty("gameExecutableSha256").GetString(), profile.GameSha256) ||
            f.GetProperty("cetVersion").GetString() != profile.Cet ||
            !EqualHash(f.GetProperty("cetOfficialSha256").GetString(), profile.CetSha256) ||
            f.GetProperty("red4extVersion").GetString() != profile.Red4 ||
            f.GetProperty("redscriptVersion").GetString() != profile.Scc ||
            !EqualHash(f.GetProperty("sccExeSha256").GetString(), profile.SccExeSha256) ||
            !EqualHash(f.GetProperty("sccLibrarySha256").GetString(), profile.SccLibrarySha256) ||
            !EqualHash(f.GetProperty("addressMapSha256").GetString(), profile.AddressMapSha256))
            throw new InvalidDataException("CP2.5 package framework identity invalid.");
        return FrameworkTarget.Cyberpunk25;
    }

    private static void VerifyOwnerTarget(string packageRoot, FrameworkTarget target,
        Dictionary<string, string> payloadHashes)
    {
        var profile = FrameworkPreflight.ProfileFor(target);
        foreach (var ownerPath in new[] { CetManifest, GrspManifest })
        {
            string path = Path.Combine(packageRoot, ownerPath);
            if (!File.Exists(path) && target == FrameworkTarget.Cyberpunk231) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var owner = doc.RootElement;
            bool cet = ownerPath == CetManifest;
            bool cp25 = cet
                ? owner.TryGetProperty("targetGame", out var declared) && declared.GetString() == "2.5"
                : owner.TryGetProperty("experimental_runtime_target", out var experimental) &&
                  experimental.TryGetProperty("game", out var game) && game.GetString() == "2.5";
            if (cp25 != (target == FrameworkTarget.Cyberpunk25))
                throw new InvalidDataException("Mixed package/owner target: " + ownerPath);
            if (!cp25) continue;
            if (cet)
            {
                var metadata = owner.GetProperty("targetCET");
                bool compatibleBuildsValid;
                if (profile.AlternateCet is null)
                    compatibleBuildsValid =
                        !metadata.TryGetProperty("compatibleOfficialBuilds", out var emptyBuilds) ||
                        (emptyBuilds.ValueKind == JsonValueKind.Array && emptyBuilds.GetArrayLength() == 0);
                else
                    compatibleBuildsValid =
                        metadata.TryGetProperty("compatibleOfficialBuilds", out var declaredBuilds) &&
                        declaredBuilds.ValueKind == JsonValueKind.Array && declaredBuilds.GetArrayLength() == 1 &&
                        declaredBuilds[0].GetProperty("version").GetString() == profile.AlternateCet &&
                        EqualHash(declaredBuilds[0].GetProperty("officialSha256").GetString(), profile.AlternateCetSha256);
                if (metadata.GetProperty("version").GetString() != profile.Cet ||
                    !EqualHash(metadata.GetProperty("officialSha256").GetString(), profile.CetSha256) ||
                    !compatibleBuildsValid ||
                    !EqualHash(metadata.GetProperty("profilerSha256").GetString(), payloadHashes[CetPayload]) ||
                    owner.GetProperty("nativeStagingRequired").GetBoolean())
                    throw new InvalidDataException("CP2.5 CET owner manifest identity invalid.");
            }
            else
            {
                var metadata = owner.GetProperty("experimental_runtime_target");
                if (metadata.GetProperty("game_file_version").GetString() != profile.GameFileVersion ||
                    metadata.GetProperty("red4ext").GetString() != profile.Red4 ||
                    !EqualHash(metadata.GetProperty("executable_sha256").GetString(), profile.GameSha256) ||
                    !EqualHash(metadata.GetProperty("address_map_sha256").GetString(), profile.AddressMapSha256) ||
                    !EqualHash(owner.GetProperty("gco_native_sha256").GetString(), payloadHashes[GrspPayload]) ||
                    owner.GetProperty("gco_native_staging_required").GetBoolean())
                    throw new InvalidDataException("CP2.5 GRSP owner manifest identity invalid.");
            }
        }
    }

    // The CI packaging step must author this manifest from exact component builds.
    // A filename or a stale release title is never sufficient for game mutation.
    public static VerifiedBundle Inspect(string packageRoot)
    {
        var manifestFile = Path.Combine(packageRoot, "components", "manifest.json");
        if (!File.Exists(manifestFile))
            return new(false, "Incomplete GCO installation: components/manifest.json not found. " +
                "Extract the complete current GCO integrated artifact into a new empty folder. " +
                "Expected: " + manifestFile);

        try
        {
            var manifestBytes = File.ReadAllBytes(manifestFile);
            using var doc = JsonDocument.Parse(manifestBytes);
            var root = doc.RootElement;
            var target = ReadTarget(root);
            bool cp25 = target == FrameworkTarget.Cyberpunk25;
            if (!root.TryGetProperty("components", out var components) || components.ValueKind != JsonValueKind.Array)
                return new(false, "Component manifest schema invalid.");

            var verified = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ownerNativeHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var normalizedRoot = Path.GetFullPath(packageRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (var item in components.EnumerateArray())
            {
                var id = item.GetProperty("id").GetString();
                var relative = item.GetProperty("executable").GetString();
                var hash = item.GetProperty("sha256").GetString();
                var source = item.GetProperty("sourceCommit").GetString();
                var runId = item.TryGetProperty("ciRun", out var run) ? run.GetInt64() : 0;
                var artifactId = item.TryGetProperty("artifactId", out var artifact) ? artifact.GetInt64() : 0;

                if (id is not ("cet" or "grsp") || string.IsNullOrWhiteSpace(relative) ||
                    string.IsNullOrWhiteSpace(hash) || hash.Length != 64 ||
                    !IsHex(source, 40) ||
                    ((id == "cet" || cp25) && (runId <= 0 || artifactId <= 0)) ||
                    (id == "grsp" && !cp25 && (!item.TryGetProperty("releaseSha256", out var release) ||
                                      !IsHex(release.GetString(), 64))) ||
                    !hash.All(Uri.IsHexDigit))
                    return new(false, "Component manifest identity, source or CI provenance is incomplete.");

                if (cp25)
                {
                    var expectedExe = id == "cet" ? "components/cet/G-CET-Runtime-Profiler.exe"
                                                  : "components/grsp/G-REDscript-Profiler.exe";
                    if (!string.Equals(relative, expectedExe, StringComparison.OrdinalIgnoreCase) ||
                        !IsHex(item.GetProperty("nativeSourceCommit").GetString(), 40) ||
                        !IsHex(item.GetProperty("nativeSha256").GetString(), 64))
                        return new(false, "CP2.5 owner producer identity incomplete.");
                    ownerNativeHashes.Add(id!, item.GetProperty("nativeSha256").GetString()!);
                }
                var full = Path.GetFullPath(Path.Combine(packageRoot, relative));
                if (!full.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(full) || verified.ContainsKey(id))
                    return new(false, "Component is missing, duplicated or outside verified package root.");

                // A public installer must also verify all DLL/payload assets and their
                // license/provenance before producing this manifest; EXE hash is necessary, not sufficient.
                using var stream = File.OpenRead(full);
                var actual = Convert.ToHexString(SHA256.HashData(stream));
                if (!actual.Equals(hash, StringComparison.OrdinalIgnoreCase))
                    return new(false, $"Component {id} executable differs from its declared hash.");
                verified[id] = full;
            }

            if (!verified.TryGetValue("cet", out var cet) || !verified.TryGetValue("grsp", out var grsp))
                return new(false, "Both CET and GRSP are required for a combined install; no unowned partial mutation.");

            if (!root.TryGetProperty("payloads", out var payloads) ||
                payloads.ValueKind != JsonValueKind.Array || payloads.GetArrayLength() != (cp25 ? 7 : 5))
                return new(false, "Required native-payload inventory absent.");
            var nativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var payloadHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in payloads.EnumerateArray())
            {
                var relative = item.GetProperty("path").GetString();
                var expected = item.GetProperty("sha256").GetString();
                if (string.IsNullOrWhiteSpace(relative) || expected?.Length != 64 ||
                    !expected.All(Uri.IsHexDigit))
                    return new(false, "Native payload identity incomplete.");
                var full = Path.GetFullPath(Path.Combine(packageRoot, relative));
                if (!full.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
                    !nativePaths.Add(relative) || !File.Exists(full))
                    return new(false, "Native payload missing, duplicated or outside verified package.");
                using var stream = File.OpenRead(full);
                if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                    return new(false, "Native payload changed: " + relative);
                payloadHashes.Add(relative, expected);
            }
            foreach (var required in new[]
            {
                "components/cet/payload/cyber_engine_tweaks.PROFILER.dll",
                "components/cet/payload/0-Engine/modules/G-CET/Scheduler.lua",
                "components/cet/payload/CETProfilerControls/init.lua",
                "components/grsp/payload/G-REDscript-Profiler.dll",
                "components/presentmon/PresentMon.exe"
            })
                if (!nativePaths.Contains(required))
                    return new(false, "Required native payload absent from manifest: " + required);
            if (cp25 &&
                (!nativePaths.Contains(CetManifest) || !nativePaths.Contains(GrspManifest) ||
                 !EqualHash(ownerNativeHashes["cet"], payloadHashes[CetPayload]) ||
                 !EqualHash(ownerNativeHashes["grsp"], payloadHashes[GrspPayload])))
                return new(false, "CP2.5 owner/native payload identity mismatch.");
            VerifyOwnerTarget(packageRoot, target, payloadHashes);
            _ = ControllerPayload.Read(packageRoot, root);
            return new(true, "Both component launchers and target-specific payloads verified.",
                cet, grsp) { Target = target, ManifestSha256 = Convert.ToHexString(SHA256.HashData(manifestBytes)) };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or KeyNotFoundException or FormatException or InvalidOperationException or InvalidDataException)
        {
            return new(false, "Invalid or unreadable component manifest: " + ex.Message);
        }
    }
}
