using System.Security.Cryptography;
using GTotalOptimizer.Core;

// Exact CP2.5 public admission against the pinned real game/framework fixture.
// This is read-only: never launch the game, load its plugins, or mutate it.
internal static class Cp25RealTargetAdmissionTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidDataException("CP25_REAL_ADMISSION: " + message);
    }

    internal static void Run(string packageRoot, string officialCetAsi,
        string gameRoot, string mode)
    {
        Check(mode is "direct" or "mo2", "unknown admission mode");
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        Check(bundle.Ready && bundle.Target == FrameworkTarget.Cyberpunk25,
            "verified CP2.5 integrated package is required: " + bundle.Detail);
        Check(File.Exists(officialCetAsi), "official CET file missing");
        var cetHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(officialCetAsi)));
        Check(cetHash.Equals(FrameworkPreflight.Cp25CetSha256, StringComparison.OrdinalIgnoreCase) ||
              cetHash.Equals(FrameworkPreflight.Cp25Cet1380Sha256, StringComparison.OrdinalIgnoreCase),
            "unreviewed CET binary identity");

        FrameworkPreflightResult admitted;
        if (mode == "direct")
        {
            // CET's temporary source-owned profiler replaces the original ASI.
            // Verify that the exact official binary would pass pre-install
            // validation without changing the disposable physical game root.
            admitted = FrameworkPreflight.Inspect(gameRoot, FrameworkTarget.Cyberpunk25,
                officialCetAsi);
        }
        else
        {
            // One explicit MO2 selected-profile winner map from the real,
            // pinned physical test files. Never infer virtual ownership.
            var winnerPaths = new[]
            {
                "bin/x64/plugins/cyber_engine_tweaks.asi",
                "red4ext/RED4ext.dll",
                "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/init.lua",
                "engine/tools/scc.exe",
                "engine/tools/scc_lib.dll",
                "engine/config/base/scripts.ini"
            };
            var effective = winnerPaths.ToDictionary(
                relative => relative,
                relative => new Mo2WinningFile(relative,
                    relative.EndsWith("cyber_engine_tweaks.asi", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetFullPath(officialCetAsi)
                        : Path.Combine(gameRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
                    "(physical test game)", 0, false),
                StringComparer.OrdinalIgnoreCase);
            var stack = new Mo2Stack(
                true, "Pinned read-only CP2.5 fixture", "CI-profile",
                0, 0, 0, 0, 0, true, true, effective, Array.Empty<string>());
            admitted = FrameworkPreflight.InspectMo2(gameRoot, stack, FrameworkTarget.Cyberpunk25);
        }

        Check(admitted.Ready && admitted.Target == FrameworkTarget.Cyberpunk25,
            mode + " valid game/framework fixture refused: " + admitted.Detail);
        Check(admitted.Gates.All(g => g.Ready),
            mode + " owner framework gates are incomplete");
        Check(FrameworkPreflight.InspectGameIdentityIssue(gameRoot, FrameworkTarget.Cyberpunk25) is null,
            mode + " executable hash/PE identity not proven");
        // The same exact CP2.5 executable must never be treated as 2.31.
        Check(!FrameworkPreflight.Inspect(gameRoot, FrameworkTarget.Cyberpunk231,
                officialCetAsi).Ready,
            mode + " CP2.5 fixture was admitted under CP2.31");

        Console.WriteLine("PASS CP2.5 " + mode.ToUpperInvariant() +
            " actual pinned executable, official CET, RED4ext and redscript preflight; " +
            "CP2.31 cross-target refusal");
    }
}
