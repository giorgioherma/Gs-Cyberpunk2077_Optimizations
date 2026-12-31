using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GTotalOptimizer.Core;

public sealed record FrameworkEvidence(bool Present, string? Version, bool StructureCompatible = true,
    string? Diagnostic = null)
{
    // Exact binary identity is required only by the explicit CP2.5 profile.
    public string? Sha256 { get; init; }
    public string? FileVersion { get; init; }
    public string? SourcePath { get; init; }
}
public enum FrameworkTarget { Cyberpunk231, Cyberpunk25 }

// Managed target facts are shared by the package verifier and installed-source
// preflight. Build pins and native owner evidence remain independently checked.
internal sealed record FrameworkProfile(string Game, string Cet, string Red4, string Scc,
    string? AlternateRed4 = null, string? GameFileVersion = null, string? GameSha256 = null,
    string? CetSha256 = null, string? AddressMapSha256 = null,
    string? SccExeSha256 = null, string? SccLibrarySha256 = null,
    string? AlternateCet = null, string? AlternateCetSha256 = null);

public sealed record GameFrameworkEvidence(
    FrameworkEvidence Game, FrameworkEvidence Cet, FrameworkEvidence ZeroEngine,
    FrameworkEvidence Red4ext, FrameworkEvidence Redscript);
// Individual UI indicators come from the SAME version/structure checks used
// for admission. This is diagnostic evidence, never an independent allow-list.
public sealed record FrameworkGateStatus(
    string Name, string Required, bool Present, string? Found, bool Ready);

public sealed record FrameworkPreflightResult(IReadOnlyList<string> Issues)
{
    public bool Ready => Issues.Count == 0;
    public FrameworkTarget Target { get; init; } = FrameworkTarget.Cyberpunk231;
    public string Detail => Ready ? $"Cyberpunk {FrameworkPreflight.ProfileFor(Target).Game} frameworks verified." : string.Join("  |  ", Issues);
    public IReadOnlyList<FrameworkGateStatus> Gates { get; init; } = Array.Empty<FrameworkGateStatus>();

    // The source-owner installation journal keeps a previously verified
    // framework baseline while active profiler files temporarily replace the
    // stock loader. A pinned baseline is verified, not a fresh disk scan.
    public static FrameworkPreflightResult FromVerifiedInstalledBaseline(
        FrameworkTarget target = FrameworkTarget.Cyberpunk231,
        string? installedRed4Version = null)
    {
        var profile = FrameworkPreflight.ProfileFor(target);
        return new(Array.Empty<string>())
        {
            Target = target,
            Gates = new FrameworkGateStatus[]
            {
                new("CET", profile.Cet, true, profile.Cet, true),
                new("0-Engine", "present", true, null, true),
                new("RED4ext", installedRed4Version == profile.Red4 ||
                    installedRed4Version == profile.AlternateRed4
                    ? installedRed4Version : profile.Red4,
                    true, installedRed4Version ?? profile.Red4, true),
                new("redscript", profile.Scc, true, profile.Scc, true)
            }
        };
    }
}

// This deliberately small list is for reporting known redscript scc.exe builds,
// not admitting older/newer compiler versions. Hashes of modified/self-built
// binaries remain UNKNOWN rather than being guessed from metadata or filenames.
public static class RedscriptCompilerFingerprints
{
    public const string Official031Exe =
        "DA2C0DE580173010C907A05FDD2F3CD2430D6E62BF748339D65060118AE32EDD";
    public const string Official031Library = GRedscript.Resolver.SccNativeCompatibility.Official031Library;
    public const string Official032Exe =
        "F7BF0A5A0986AEC61D360AE79A3E957B8E21C0781309193A2A056C7BDE0E90BC";
    public const string Official032Library = GRedscript.Resolver.SccNativeCompatibility.Official032Library;

    public static string? IdentifyExecutable(string? sha256) => sha256?.ToUpperInvariant() switch
    {
        "CE40C4663E3E20DDD0BF8173DEC993699C597832D09F87636EDAADEAEB6D344B" => "0.5.28",
        "8FE63C150ABCDD04E67419F3B144CC0652761C3B636D2978438721609ABB93F7" => "0.5.30",
        Official031Exe => "0.5.31",
        Official032Exe => "0.5.32",
        _ => null
    };
}

// Source-based admission: a folder alone is never proof of framework compatibility.
public static class FrameworkPreflight
{
    // CP2.5 ABI provenance: integrations/three-profiler-test/Cet-PackagePins.psd1
    // Known official game and CET bytes, NOT a mod source-version allowlist.
    public const string Cp25GameFileVersion = "3.0.88.46235";
    public const string Cp25AddressMapSha256 = "EAB304F38074145AB5EF53E2AA741576BA00674138761FAFFF23252005948FD4";
    public const string Cp25GameSha256 = "D36E74C47592E9C656AE250078CB40B2BE63C782AF5BFBEFF2280D43E653FAB4";
    public const string Cp25CetSha256 = "F0ACDAD154BD0033583E0F6E675EA18B4BDB60CDA28133D792A4674E6D7F228A";
    public const string Cp25Cet1380Sha256 = "ACB12B25CFCF77C3F5A84DF7CD4F4AE5074B8269E7C7389F349E12B237F88D6E";
    private static readonly FrameworkProfile LegacyProfile = new("2.31", "1.37.1", "1.30.0", "0.5.31",
        SccExeSha256: RedscriptCompilerFingerprints.Official031Exe,
        SccLibrarySha256: RedscriptCompilerFingerprints.Official031Library);
    private static readonly FrameworkProfile Cp25Profile = new("2.5", "1.38.1", "1.31.0", "0.5.32",
        "1.31.1", Cp25GameFileVersion, Cp25GameSha256, Cp25CetSha256, Cp25AddressMapSha256,
        RedscriptCompilerFingerprints.Official032Exe, RedscriptCompilerFingerprints.Official032Library,
        AlternateCet: "1.38.0", AlternateCetSha256: Cp25Cet1380Sha256);

    internal static FrameworkProfile ProfileFor(FrameworkTarget target) => target switch
    {
        FrameworkTarget.Cyberpunk231 => LegacyProfile,
        FrameworkTarget.Cyberpunk25 => Cp25Profile,
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    private static readonly Regex Token = new(
        @"(?<![0-9])v?(?<number>[0-9]+\.[0-9]+(?:\.[0-9]+){0,2})(?![0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(200));
    private static int[]? Parts(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return null;
        Match match;
        try { match = Token.Match(version); }
        catch (RegexMatchTimeoutException) { return null; }
        if (!match.Success) return null;
        var raw = match.Groups["number"].Value.Split('.');
        if (raw.Length < 2 || raw.Length > 4) return null;
        var p = new int[4];
        for (var i = 0; i < raw.Length; i++)
            if (!int.TryParse(raw[i], out p[i])) return null;
        return p;
    }
    private static int Compare(int[] a, int[] b)
    {
        for (var i = 0; i < 4; i++)
            if (a[i] != b[i]) return a[i].CompareTo(b[i]);
        return 0;
    }
    private static void Check(FrameworkEvidence evidence, string name, string target,
        IList<string> failures, bool game = false,
        bool checkStructure = true)
    {
        if (!evidence.Present)
        {
            failures.Add(game ? "Cyberpunk 2077 " + target + " is required" : name + " " + target + " is missing");
            return;
        }
        if (checkStructure && !evidence.StructureCompatible)
        {
            failures.Add(name + " required profiling interfaces are missing or incompatible");
            return;
        }
        if (!string.IsNullOrWhiteSpace(evidence.Diagnostic))
        {
            failures.Add(evidence.Diagnostic);
            return;
        }
        var found = Parts(evidence.Version);
        if (found is null)
        {
            failures.Add(name + " compatibility could not be verified");
            return;
        }
        var required = game && target == "2.31" ? new[] { 2, 3, 1, 0 } : Parts(target)!;
        var valid = Compare(found, required) == 0;
        if (game && evidence.Version?.Trim() == target) valid = true;
        if (!valid)
            failures.Add(game ? "Cyberpunk 2077 " + target + " is required; found " + evidence.Version :
                name + " requires " + target + "; found " + evidence.Version);
    }

    public static FrameworkPreflightResult Evaluate(GameFrameworkEvidence installed) =>
        Evaluate(installed, FrameworkTarget.Cyberpunk231);

    // Explicit, read-only target evaluation; not a package admission.
    // The existing application continues to use the 2.31 default until
    // matched CP2.5 owner payloads and transaction proof are wired.
    public static FrameworkPreflightResult Evaluate(GameFrameworkEvidence installed, FrameworkTarget target)
    {
        var versions = ProfileFor(target);
        var problems = new List<string>();
        var gameEvidence = installed.Game;
        if (versions.GameSha256 is not null)
        {
            var issue = GameIdentityIssue(gameEvidence, versions);
            if (issue is not null)
                problems.Add(issue);
            else
                Check(gameEvidence with { Version = versions.Game }, "Cyberpunk 2077", versions.Game, problems, game: true);
        }
        else
            Check(gameEvidence, "Cyberpunk 2077", versions.Game, problems, game: true);

        // Evaluate each gate exactly once against the existing admission logic.
        // Measure whether the SAME check added an issue; do not parse error
        // strings or invent a separate UI compatibility decision.
        var count = problems.Count;
        var cetRequired = versions.Cet;
        var cetSha256 = versions.CetSha256;
        var foundCet = Parts(installed.Cet.Version);
        var matchesPrimaryCet = foundCet is not null &&
            Compare(foundCet, Parts(versions.Cet)!) == 0;
        var matchesAlternateCet = versions.AlternateCet is { } alternateCet &&
            foundCet is not null && Compare(foundCet, Parts(alternateCet)!) == 0;
        if (matchesAlternateCet)
        {
            cetRequired = versions.AlternateCet!;
            cetSha256 = versions.AlternateCetSha256;
        }
        var cetCheckRequirement = versions.AlternateCet is { } supportedCet &&
            !matchesPrimaryCet && !matchesAlternateCet
                ? versions.Cet + " or " + supportedCet
                : cetRequired;
        Check(installed.Cet, "CET", cetCheckRequirement, problems);
        if (cetSha256 is not null && installed.Cet.Present &&
            !string.Equals(installed.Cet.Sha256, cetSha256, StringComparison.OrdinalIgnoreCase))
            problems.Add($"CET {cetRequired} original binary identity could not be verified against the official release.");
        var cet = new FrameworkGateStatus("CET", cetCheckRequirement,
            installed.Cet.Present, installed.Cet.Version, problems.Count == count);

        return EvaluateRemaining(installed.ZeroEngine, installed.Red4ext, installed.Redscript, target, problems, cet);
    }

    // Only the temporarily replaced CET loader inherits the verified baseline.
    public static FrameworkPreflightResult InspectInstalledDependencies(string gameRoot, FrameworkTarget target)
    {
        var baseline = FrameworkPreflightResult.FromVerifiedInstalledBaseline(target);
        var red4 = Path.Combine(gameRoot, "red4ext", "RED4ext.dll");
        return EvaluateRemaining(InspectZeroEngine(gameRoot), new(File.Exists(red4), PeVersion(red4)),
            InspectRedscript(gameRoot), target, new List<string>(), baseline.Gates[0]);
    }

    private static FrameworkPreflightResult EvaluateRemaining(FrameworkEvidence zeroEngine,
        FrameworkEvidence red4ext, FrameworkEvidence compiler, FrameworkTarget target,
        List<string> problems, FrameworkGateStatus cet)
    {
        var versions = ProfileFor(target);
        // 0-Engine is presence-only: folder + init.lua, with no version lock.
        // CET's Resolver owns all remaining module/source compatibility.
        if (!zeroEngine.Present)
            problems.Add("0-Engine is missing from CET mods (expected 0-Engine/init.lua)");
        var engine = new FrameworkGateStatus("0-Engine", "present",
            zeroEngine.Present, null, zeroEngine.Present);

        var count = problems.Count;
        // The native build/SDK provenance remains 1.31.0. RED4ext 1.31.1
        // changes compiler arguments and filesystem path handling, not the
        // SDK or game relocations. Admit only these two reviewed versions.
        var red4Required = versions.Red4;
        if (versions.AlternateRed4 is { } alternate)
        {
            var found = Parts(red4ext.Version);
            if (found is not null && Compare(found, Parts(alternate)!) == 0)
                red4Required = alternate;
            Check(red4ext, "RED4ext", red4Required, problems);
            if (problems.Count != count)
            {
                red4Required = versions.Red4 + " or " + alternate;
                problems[count] = problems[count].Replace(versions.Red4, red4Required, StringComparison.Ordinal);
            }
        }
        else Check(red4ext, "RED4ext", red4Required, problems);
        var red4 = new FrameworkGateStatus("RED4ext", red4Required,
            red4ext.Present, red4ext.Version, problems.Count == count);

        count = problems.Count;
        Check(compiler, "redscript", versions.Scc, problems);
        var redscript = new FrameworkGateStatus("redscript", versions.Scc,
            compiler.Present, compiler.Version, problems.Count == count);

        return new(problems) { Target = target, Gates = new[] { cet, engine, red4, redscript } };
    }

    private static string? PeVersion(string path, bool productOnly = false)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            if (Parts(info.ProductVersion) is not null) return info.ProductVersion;
            if (!productOnly && Parts(info.FileVersion) is not null) return info.FileVersion;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return null;
    }

    // Display the actual unchanged RED4ext binary after CET is temporarily
    // replaced. The durable owner journal remains the authority for admission;
    // this read does not re-open that decision or hash the game executable.
    public static string? ReadApprovedRed4extVersion(string gameRoot, FrameworkTarget target)
    {
        var version = PeVersion(Path.Combine(gameRoot, "red4ext", "RED4ext.dll"));
        var actual = Parts(version);
        if (actual is null) return null;
        var profile = ProfileFor(target);
        if (Compare(actual, Parts(profile.Red4)!) == 0) return profile.Red4;
        if (profile.AlternateRed4 is { } alternate &&
            Compare(actual, Parts(alternate)!) == 0) return alternate;
        return null;
    }

    // Bounded, read-only SHA-256 fingerprinting; never invokes the compiler.
    private static string? FileSha256(string path, long maximumBytes = 16L * 1024 * 1024) =>
        FileSha256(path, maximumBytes, out _);

    private static string? FileSha256(string path, long maximumBytes, out string? failure)
    {
        failure = null;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length == 0 || file.Length > maximumBytes)
            {
                failure = $"File size {file.Length} is outside the expected range (1–{maximumBytes} bytes).";
                return null;
            }
            return Convert.ToHexString(SHA256.HashData(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = ex.Message;
            return null;
        }
    }

    private static string? GameIdentityIssue(FrameworkEvidence evidence, FrameworkProfile profile)
    {
        string prefix = $"Cyberpunk {profile.Game}: ";
        string path = evidence.SourcePath ?? "bin/x64/Cyberpunk2077.exe";
        if (!evidence.Present)
            return prefix + $"executable unavailable. Select or repair the supported game folder, then REFRESH/VERIFY. File: {path}";
        if (evidence.Sha256 is null)
            return prefix + $"could not read executable SHA-256. Close Cyberpunk, check read permissions and REFRESH/VERIFY. File: {path}. {evidence.Diagnostic}";
        if (!string.Equals(evidence.Sha256, profile.GameSha256, StringComparison.OrdinalIgnoreCase))
            return prefix + $"executable identity: hash mismatch. Select the matching GCO/game build or verify game files, then REFRESH/VERIFY. File: {path}; found {evidence.Version ?? "unknown"} (PE {evidence.FileVersion ?? "unknown"}); required PE {profile.GameFileVersion}; SHA-256 found {evidence.Sha256}; expected {profile.GameSha256}.";
        if (Parts(evidence.FileVersion) is not { } actual ||
            Compare(actual, Parts(profile.GameFileVersion)!) != 0 || evidence.Diagnostic is not null)
            return prefix + $"executable metadata could not be verified. Check the game files and REFRESH/VERIFY. File: {path}; found PE {evidence.FileVersion ?? "unknown"}; required {profile.GameFileVersion}. {evidence.Diagnostic}";
        return null;
    }

    internal static string? InspectGameIdentityIssue(string gameRoot, FrameworkTarget target)
    {
        var profile = ProfileFor(target);
        if (profile.GameSha256 is null) return null;
        var path = Path.Combine(gameRoot, "bin", "x64", "Cyberpunk2077.exe");
        return GameIdentityIssue(InspectGame(path, target), profile);
    }

    internal static bool HasCp25ExecutableIdentity(string gameRoot) =>
        InspectGameIdentityIssue(gameRoot, FrameworkTarget.Cyberpunk25) is null;

    private static FrameworkEvidence InspectGame(string path, FrameworkTarget target)
    {
        var present = File.Exists(path);
        var evidence = new FrameworkEvidence(present, PeVersion(path, productOnly: true)) { SourcePath = path };
        if (!present || ProfileFor(target).GameSha256 is null) return evidence;
        var hash = FileSha256(path, 2L * 1024 * 1024 * 1024, out var failure);
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            // The localized FileVersion string is display metadata. The
            // exact ABI version comes from VS_FIXEDFILEINFO's four numeric
            // components; keep the exact image digest as a separate gate.
            return evidence with
            {
                Sha256 = hash, Diagnostic = failure,
                FileVersion = FormattableString.Invariant(
                    $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}")
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return evidence with { Sha256 = hash, Diagnostic = failure ?? ex.Message };
        }
    }

    private static FrameworkEvidence InspectCet(string path, FrameworkTarget target)
    {
        var evidence = new FrameworkEvidence(File.Exists(path), PeVersion(path));
        return ProfileFor(target).CetSha256 is not null && evidence.Present
            ? evidence with { Sha256 = FileSha256(path, 128L * 1024 * 1024) }
            : evidence;
    }

    // GCO's 0-Engine gate is intentionally limited to folder+init.lua existence.
    // CET's Resolver/Generator determines what, if anything, can be injected.
    private static FrameworkEvidence InspectZeroEngine(string gameRoot)
    {
        var folder = Path.Combine(gameRoot, "bin", "x64", "plugins",
            "cyber_engine_tweaks", "mods", "0-Engine");
        return new(Directory.Exists(folder) &&
            File.Exists(Path.Combine(folder, "init.lua")), null);
    }

    // redscript is the standalone script compiler, NOT a RED4ext plugin.
    // Upstream 0.5.31 package: engine/tools/scc.exe + scc_lib.dll, and
    // engine/config/base/scripts.ini. Read-only: do not execute the compiler
    // to determine its version (that could compile/change the user's game).
    public static FrameworkEvidence InspectRedscript(string gameRoot)
    {
        var tools = Path.Combine(gameRoot, "engine", "tools");
        var compiler = Path.Combine(tools, "scc.exe");
        var library = Path.Combine(tools, "scc_lib.dll");
        var alternateLibrary = Path.Combine(tools, "scc.dll");
        var config = Path.Combine(gameRoot, "engine", "config", "base", "scripts.ini");

        return InspectRedscriptFiles(compiler, library, alternateLibrary, config);
    }

    private static FrameworkEvidence InspectRedscriptFiles(string compiler, string library,
        string alternateLibrary, string config)
    {
        var hasExe = File.Exists(compiler);
        var hasLibrary = File.Exists(library);
        var hasAlternate = File.Exists(alternateLibrary);
        var hasConfig = File.Exists(config);
        // Recognize only known executable fingerprints for console diagnostics.
        // Both known target pairs require the exact matching companion library.
        // Evaluate still enforces the explicitly selected game profile.
        var shape = hasExe && hasLibrary && hasConfig;
        var version = hasExe
            ? RedscriptCompilerFingerprints.IdentifyExecutable(FileSha256(compiler))
            : null;
        var expectedLibrary = version switch
        {
            "0.5.31" => RedscriptCompilerFingerprints.Official031Library,
            "0.5.32" => RedscriptCompilerFingerprints.Official032Library,
            _ => null
        };
        var mismatch = shape && expectedLibrary is not null &&
            FileSha256(library) != expectedLibrary;
        return new(
            hasExe || hasLibrary || hasAlternate || hasConfig,
            mismatch ? null : version,
            shape,
            mismatch ? "redscript " + version + " scc.exe recognized, but scc_lib.dll does not match the official " + version + " release. Reinstall matching redscript files." : null);
    }

    // Same compatibility rules, but use the selected profile's winning
    // loose-file bytes. Runtime native loading remains a separate test.
    public static FrameworkPreflightResult InspectMo2(string gameRoot, Mo2Stack stack) =>
        InspectMo2(gameRoot, stack, null, FrameworkTarget.Cyberpunk231);

    public static FrameworkPreflightResult InspectMo2(string gameRoot, Mo2Stack stack,
        FrameworkTarget target) => InspectMo2(gameRoot, stack, null, target);

    internal static FrameworkPreflightResult InspectMo2(string gameRoot, Mo2Stack stack,
        string? verifiedOriginalCet) =>
        InspectMo2(gameRoot, stack, verifiedOriginalCet, FrameworkTarget.Cyberpunk231);

    internal static FrameworkPreflightResult InspectMo2(string gameRoot, Mo2Stack stack,
        string? verifiedOriginalCet, FrameworkTarget target)
    {
        if (!stack.Ready || !stack.ProfileVerified || stack.GameOnlyFallback)
            throw new InvalidDataException("MO2 selected-profile framework inventory is unverified.");
        string Winner(string relative) => stack.Winner(relative) ?? "";
        var exe = Path.Combine(gameRoot, "bin", "x64", "Cyberpunk2077.exe");
        var cet = verifiedOriginalCet ?? Winner("bin/x64/plugins/cyber_engine_tweaks.asi");
        var red4 = Winner("red4ext/RED4ext.dll");
        return Evaluate(new(
            InspectGame(exe, target),
            InspectCet(cet, target),
            new(File.Exists(Winner("bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/init.lua")), null),
            new(File.Exists(red4), PeVersion(red4)),
            InspectRedscriptFiles(Winner("engine/tools/scc.exe"),
                Winner("engine/tools/scc_lib.dll"), Winner("engine/tools/scc.dll"),
                Winner("engine/config/base/scripts.ini"))), target);
    }

    public static FrameworkPreflightResult Inspect(string gameRoot) =>
        Inspect(gameRoot, FrameworkTarget.Cyberpunk231);

    public static FrameworkPreflightResult Inspect(string gameRoot, FrameworkTarget target) =>
        Inspect(gameRoot, target, null);

    // Direct owner backup is read-only. Verify its exact official identity
    // using the same evaluator, not the temporary installed profiler ASI.
    internal static FrameworkPreflightResult Inspect(string gameRoot, FrameworkTarget target,
        string? verifiedOriginalCet)
    {
        var exe = Path.Combine(gameRoot, "bin", "x64", "Cyberpunk2077.exe");
        var cet = verifiedOriginalCet ?? Path.Combine(gameRoot, "bin", "x64", "plugins", "cyber_engine_tweaks.asi");
        var red4 = Path.Combine(gameRoot, "red4ext", "RED4ext.dll");
        return Evaluate(new(
            InspectGame(exe, target),
            InspectCet(cet, target),
            InspectZeroEngine(gameRoot),
            new(File.Exists(red4), PeVersion(red4)),
            InspectRedscript(gameRoot)), target);
    }
}
