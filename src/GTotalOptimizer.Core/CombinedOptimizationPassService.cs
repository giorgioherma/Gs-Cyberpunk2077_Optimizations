using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GRedscript.Resolver;

namespace GTotalOptimizer.Core;

/// <summary>
/// One GCO Generate action. CET's authoritative Resolver supplies Lua/native
/// output, the GCO-local ordered Resolver supplies REDscript sources, and
/// CI validates official SCC 0.5.31 separately; runtime generation never invokes it.
/// All work is isolated. One combined pass; mixed MO2 deployment can require two ZIPs.
/// </summary>
public sealed record CombinedPassOutcome(
    string ZipPath, int CetFiles, int RedscriptFiles, int GeneratedFiles,
    int CetTransforms, int RedscriptEdits)
{
    public string? DirectZipPath { get; init; }
    public bool NativeRuntimeReplacementIncluded { get; init; }
    public bool ControllerPayloadIncluded { get; init; }
    public int AppliedRedscriptRules { get; init; }
    // Source-owned applied outputs may span several files per rule. Count
    // distinct rule IDs, not completed-file rows or refused operations.
    public int GenericRedscriptRules { get; init; }
    public int SemanticRedscriptRules { get; init; }
    public int GenericRedscriptEdits { get; init; }
    public int SemanticRedscriptEdits { get; init; }
    public int CetSkipped { get; init; }
    public CetSkipDetail[] CetSkipDetails { get; init; } = [];
    public RedscriptGenerationPlan.SkippedRule[] RedscriptSkipped { get; init; } = [];
    public bool HotscenesEnglishOnlyRequested { get; init; }
    public int HotscenesEnglishOnlyEdits { get; init; }
}

public sealed record CombinedPassAvailability(
    int CetOptimizationTransforms, int RedscriptEdits,
    RedscriptGenerationPlan.SkippedRule[] RedscriptSkipped)
{
    public string? RedscriptUnavailable { get; init; }
    public bool NativeRuntimeReplacementAvailable { get; init; }
    // Support payloads (including G-Controller) accompany an admitted pass;
    // their installed state never independently creates optimization work.
    public bool HasNewOptimizations => CetOptimizationTransforms > 0 || RedscriptEdits > 0 ||
        NativeRuntimeReplacementAvailable;
    internal void RequireNewOptimizations()
    {
        if (!HasNewOptimizations) throw new NoNewOptimizationsException();
    }
    public int RedscriptOptimizationCount { get; init; }
    // One physical source mod is counted once, regardless of files/edits.
    public string[] CetOptimizedModNames { get; init; } = [];
    public int RedscriptOptimizedModCount { get; init; }
    public int RedscriptSourceModCount { get; init; }
    // Measured callback families from GRSP's callback-pressure evidence.
    // Null means no usable family evidence, never silently report zero.
    public int? RedscriptCallbackFamilyCount { get; init; }
    public int RedscriptSemanticRuleCount { get; init; }

    // Count actual applied rule families, not individual rewritten expressions
    // or configured catalogue entries. A multi-file stage counts once.
    internal static int CountCompletedRedscriptOptimizations(
        IEnumerable<RedscriptGenerationPlan.OutputItem> completed) =>
        completed.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count();
}

public sealed class NoNewOptimizationsException : InvalidOperationException
{
    public NoNewOptimizationsException() : base(
        "NO NEW OPTIMIZATIONS AVAILABLE. Installed compatible optimizations are already present.") { }
}

public sealed class CombinedOptimizationPassService
{
    private readonly CetReadOnlyAnalysisService cet = new();
    // Distinct from immutable profiler RESULTS; date and time name a pass.
    internal static string GeneratedPassFolder(string packageRoot, DateTime when) =>
        Path.Combine(Path.GetFullPath(packageRoot), "generated_optimizations",
            "pass-" + when.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));

    // Name the actual ZIP chronologically, not just its timestamped folder.
    // Recognize previously published unnumbered passes as part of the sequence.
    // Only complete ZIP + external ownership sidecar pairs count; temporary
    // pending folders, incomplete work, and unrelated files do not.
    internal static string NextGeneratedPassZipName(string outputRoot)
    {
        const string stem = "G-Cyberpunk2077_Optimization_Pass";
        int completePasses = 0;
        int highestNumber = 0;
        foreach (string directory in Directory.EnumerateDirectories(outputRoot,
                     "pass-*", SearchOption.TopDirectoryOnly))
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("GCO_LINKED_PUBLISHED_PASS_DIRECTORY");
            bool complete = false;
            foreach (string zip in Directory.EnumerateFiles(directory, "*.zip",
                         SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(zip);
                if (name.EndsWith("_DIRECT.zip", StringComparison.OrdinalIgnoreCase))
                    name = name[..^11] + ".zip";
                int number = 0;
                if (!name.Equals(stem + ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    if (!name.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string suffix = name[(stem.Length + 1)..^4];
                    if (!int.TryParse(suffix, NumberStyles.None,
                            CultureInfo.InvariantCulture, out number) || number < 1)
                        continue;
                }
                if (!File.Exists(zip + ".ownership.json"))
                    continue;
                if ((File.GetAttributes(zip) & FileAttributes.ReparsePoint) != 0 ||
                    (File.GetAttributes(zip + ".ownership.json") &
                        FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("GCO_LINKED_PUBLISHED_PASS_FILE");
                complete = true;
                highestNumber = Math.Max(highestNumber, number);
            }
            if (complete) completePasses++;
        }
        int next = checked(Math.Max(completePasses, highestNumber) + 1);
        return stem + "_" + next.ToString("D4", CultureInfo.InvariantCulture) + ".zip";
    }

    // Read-only, source-proven admission for the Page 2 Generate button.
    // Uses the SAME CET owner and REDscript one-pass source generator as
    // Generate, but stages only to an exclusive disposable directory. This
    // does not publish a ZIP or touch installed source or G-GC preferences.
    private static async Task<RedscriptGenerationPlan.StageResult?> StageRedscriptAsync(
        string package, string session, string game, string plan, string analysis,
        string output, string? refusal, CancellationToken token)
    {
        if (refusal is not null) return null;
        return await Task.Run(() =>
        {
            Program.AnalyzeCollected(session, game, analysis);
            token.ThrowIfCancellationRequested();
            string owner = Path.Combine(package, "components", "redruntime", "owner");
            return RedscriptGenerationPlan.Stage(game, plan, analysis, output,
                Directory.Exists(owner) ? owner : null);
        }, token).ConfigureAwait(false);
    }

    public async Task<CombinedPassAvailability> InspectAvailableAsync(
        string packageRoot, string gameRoot, string sessionId,
        CancellationToken token = default,
        IProgress<WorkflowStepProgress>? progress = null, Mo2AnalysisSource? mo2Source = null)
    {
        string package = Path.GetFullPath(packageRoot);
        string game = Path.GetFullPath(gameRoot);
        var captured = CollectedCaptureStore.ReadRestored(package, game, sessionId);
        if ((captured.Mo2Source is not null) != (mo2Source is not null))
            throw new InvalidDataException("The capture requires its original source provider.");
        mo2Source?.RequireBinding(captured);
        string effectiveGame = mo2Source?.Root ?? game;
        if (captured.Cet is null || captured.Redscript is null)
            throw new InvalidDataException("GCO_BOTH_COMPLETED_CAPTURE_DOMAINS_REQUIRED");
        string session = CollectedCaptureStore.SessionFolder(package, sessionId);
        string plan = Path.Combine(session, "REDscript_GenerationPlan.json");
        var refusal = Program.RedscriptRefusal(session);
        if (refusal is null && !File.Exists(plan))
            throw new InvalidDataException("Analyze must create a valid REDscript source plan first.");

        string temp = Path.Combine(Path.GetTempPath(), "GCO-Availability-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            // Personal Hotscenes source reduction is an explicit Generate
            // opt-in. Never execute it during read-only Analyze.
            var cetResult = await cet.GenerateCetStagedAsync(
                package, game, sessionId, Path.Combine(temp, "cet-owner.zip"),
                token, hotscenesEnglishOnly: false, mo2Source: mo2Source,
                includeSupportWhenNoCetWork: false).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            progress?.Report(new(3, 5, "ANALYZE / CET CHANGES VERIFIED"));
            string analysis = Path.Combine(temp, "redscript-analysis.json");
            var red = await StageRedscriptAsync(package, session, effectiveGame, plan, analysis,
                Path.Combine(temp, "redscript-stage"), refusal, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            mo2Source?.VerifyCurrent(token);
            return new(cetResult.OptimizationTransformCount,
                red?.AppliedEdits ?? 0, red?.Skipped ?? [])
            {
                NativeRuntimeReplacementAvailable = cetResult.NativeReplacement is not null,
                RedscriptUnavailable = refusal,
                RedscriptOptimizationCount = CombinedPassAvailability
                    .CountCompletedRedscriptOptimizations((red?.Completed ?? [])),
                CetOptimizedModNames = cetResult.OptimizedModNames,
                RedscriptSemanticRuleCount = (red?.Completed ?? [])
                    .Where(item => item.Order > 10)
                    .Select(item => item.Id).Distinct(StringComparer.Ordinal).Count(),
                RedscriptSourceModCount = DistinctRedscriptSourceModNames(
                    Directory.EnumerateFiles(Path.Combine(effectiveGame, "r6", "scripts"),
                            "*.reds", SearchOption.AllDirectories)
                        .Select(file => Path.GetRelativePath(
                            Path.Combine(effectiveGame, "r6", "scripts"), file)))
                    .Length,
                RedscriptOptimizedModCount = DistinctRedscriptSourceModNames(
                    Directory.Exists(Path.Combine(temp, "redscript-stage",
                            "effective-preview", "r6", "scripts"))
                        ? Directory.EnumerateFiles(Path.Combine(temp,
                            "redscript-stage", "effective-preview", "r6", "scripts"),
                            "*.reds", SearchOption.AllDirectories)
                            .Select(file => Path.GetRelativePath(Path.Combine(temp,
                                "redscript-stage", "effective-preview", "r6", "scripts"),
                                file))
                        : Array.Empty<string>()).Length,
                RedscriptCallbackFamilyCount = red is null ? null : ReadMeasuredRedscriptCallbackFamilies(analysis)
            };
        }
        finally
        {
            if (Directory.Exists(temp))
                try { Directory.Delete(temp, recursive: true); }
                catch (IOException) { /* isolated preview cleanup only */ }
                catch (UnauthorizedAccessException) { }
        }
    }

    // REDscript's source tree has owner folders and occasionally loose .reds
    // files. A loose source is one source unit; nested files share their first
    // physical folder. This is not a count of rewritten expressions or rules.
    internal static string[] DistinctRedscriptSourceModNames(
        IEnumerable<string> relativeFiles)
    {
        var mods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string source in relativeFiles)
        {
            string relative = source.Replace('\\', '/');
            string[] parts = relative.Split('/');
            if (parts.Any(x => x is "" or "." or "..") ||
                !relative.EndsWith(".reds", StringComparison.OrdinalIgnoreCase) ||
                Path.IsPathRooted(relative))
                throw new InvalidDataException("GCO_REDSCRIPT_MOD_SOURCE_PATH_INVALID");
            mods.Add(parts.Length > 1 ? parts[0] : "(root)/" + parts[0]);
        }
        return mods.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    // GRSP's own sealed callback-pressure rows already classify measured
    // callback families. We read its disposable native analysis output rather
    // than mistaking the 10 generic generator families for callback families.
    internal static int? ReadMeasuredRedscriptCallbackFamilies(string analysisPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(analysisPath));
        if (!document.RootElement.TryGetProperty("rawTables", out var tables) ||
            !tables.TryGetProperty("Developer/RSP_CallbackPressure.csv", out var table) ||
            !table.TryGetProperty("rows", out var rows) ||
            rows.ValueKind != JsonValueKind.Array)
            return null;
        var families = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object ||
                !row.TryGetProperty("callback_family", out var family) ||
                family.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(family.GetString()))
                return null;
            families.Add(family.GetString()!);
        }
        return families.Count > 0 ? families.Count : null;
    }

    public async Task<CombinedPassOutcome> GenerateAsync(
        string packageRoot, string gameRoot, string sessionId,
        CancellationToken token = default, bool hotscenesEnglishOnly = false,
        IProgress<WorkflowStepProgress>? progress = null)
    {
        string package = Path.GetFullPath(packageRoot);
        string game = Path.GetFullPath(gameRoot);
        var captured = CollectedCaptureStore.ReadRestored(package, game, sessionId);
        using var mo2Source = captured.Mo2Source is null ? null :
            await Task.Run(() => Mo2AnalysisSource.Create(captured, token), token).ConfigureAwait(false);
        string effectiveGame = mo2Source?.Root ?? game;
        if (captured.Cet is null || captured.Redscript is null)
            throw new InvalidDataException("GCO_BOTH_COMPLETED_CAPTURE_DOMAINS_REQUIRED");
        string session = CollectedCaptureStore.SessionFolder(package, sessionId);
        string plan = Path.Combine(session, "REDscript_GenerationPlan.json");
        var refusal = Program.RedscriptRefusal(session);
        if (refusal is null && !File.Exists(plan))
            throw new InvalidDataException(
                "Run Analyze before Generate; a source-checked REDscript plan is required.");

        // The CP2.5 framework still consumes installed source on a CET-only pass.
        var supportSource = refusal is null ? null :
            RedscriptGenerationPlan.FingerprintCurrentSources(effectiveGame);
        // Every intermediate is under a new exclusive path, never the game,
        // immutable capture, old pass, or a shared/previous partial folder.
        string temp = Path.Combine(Path.GetTempPath(), "GCO-Combined-Pass-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string cetZip = Path.Combine(temp, "cet-owner.zip");
            var cetResult = await cet.GenerateCetStagedAsync(
                package, game, sessionId, cetZip, token,
                hotscenesEnglishOnly, mo2Source).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            progress?.Report(new(1, 6, "GENERATE / CET OPTIMIZATIONS READY"));
            string analysis = Path.Combine(temp, "redscript-analysis.json");
            string planOutput = Path.Combine(temp, "redscript-stage");
            string frameworkOwner = Path.Combine(package, "components", "redruntime", "owner");
            var red = await StageRedscriptAsync(package, session, effectiveGame, plan, analysis,
                planOutput, refusal, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();

            progress?.Report(new(3, 6, "GENERATE / REDSCRIPT OPTIMIZATIONS READY"));
            // G-GC delivery and prior-runtime migration are support-only.
            // Do not publish a ZIP when neither owner has real new work.
            var applicable = new CombinedPassAvailability(
                cetResult.OptimizationTransformCount, red?.AppliedEdits ?? 0, red?.Skipped ?? [])
            {
                NativeRuntimeReplacementAvailable = cetResult.NativeReplacement is not null
            };
            // Same admission predicate as Analyze. No support staging or
            // publication for a no-op, regardless of controller state.
            applicable.RequireNewOptimizations();
            var controller = ControllerPayload.Load(package);
            bool controllerIncluded = controller is not null;

            string overlay = Path.Combine(temp, "game-overlay");
            Directory.CreateDirectory(overlay);
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool nativeOnly = applicable.NativeRuntimeReplacementAvailable &&
                applicable.CetOptimizationTransforms == 0 && applicable.RedscriptEdits == 0;
            int cetFiles = cetResult.FileCount == 0 ? 0 :
                CopyOwnerZip(cetZip, overlay, owners, nativeOnly);
            int redFiles = nativeOnly ? 0 : CopyScriptPreview(Path.Combine(
                planOutput, "effective-preview", "r6", "scripts"),
                overlay, owners);
            if (cetFiles == 0 && redFiles == 0)
                throw new InvalidDataException(
                    "GCO_GENERATOR_REPORTED_EDITS_BUT_EMITTED_NO_SOURCE");
            if (controllerIncluded) controller!.Stage(overlay, owners);

            // The complete verified G-REDruntime core accompanies every REAL
            // optimization pass, like the CET-owned 0-Engine/G-GC/native support.
            // If the player already has a framework file (including a compatible
            // customization), package those exact installed bytes, not an older
            // historical version. Generated source takes precedence.
            if (!nativeOnly)
                _ = CopyCompleteFramework(effectiveGame, overlay, frameworkOwner, owners);

            // Official SCC compilation belongs to CI; no compiler binaries
            // or profiler payloads are shipped in the optimized game ZIP.

            progress?.Report(new(4, 6, "GENERATE / COMBINED SOURCE STAGED"));

            string finalFolder = GeneratedPassFolder(package, DateTime.Now);
            string outputRoot = Path.GetDirectoryName(finalFolder)!;
            Directory.CreateDirectory(outputRoot);
            if ((File.GetAttributes(outputRoot) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked generated_optimizations directory refused.");
            if (Directory.Exists(finalFolder) || File.Exists(finalFolder))
                throw new IOException("An optimization pass already has this timestamp.");

            // Publish only after both ZIP and external owner report are
            // complete. A same-volume folder move exposes them together.
            string stagedFolder = Path.Combine(outputRoot,
                ".pass-pending-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagedFolder);
            string zipName = NextGeneratedPassZipName(outputRoot);
            string final = Path.Combine(finalFolder, zipName);
            string? directFinal = null;
            try
            {
                var allOutput = CollectOutput(overlay, owners, effectiveGame, token);
                var omittedPaths = FindIdenticalFrameworkFiles(overlay, effectiveGame,
                    frameworkOwner, owners, token).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var omitted = allOutput.Where(e => omittedPaths.Contains(e.Path)).ToArray();
                var indexed = allOutput.Where(e => !omittedPaths.Contains(e.Path)).ToList();
                // Report the actual published payload, not the full pre-filter staging inventory.
                cetFiles -= omitted.Count(e => !e.Path.StartsWith("r6/", StringComparison.OrdinalIgnoreCase));
                redFiles -= omitted.Count(e => e.Owner.StartsWith("REDscript/", StringComparison.OrdinalIgnoreCase));
                if (indexed.All(e => ControllerPayload.IsPath(e.Path)))
                    throw new NoNewOptimizationsException();
                var direct = mo2Source is null
                    ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    : Mo2PassDeployment.DirectPaths(indexed.Select(e => e.Path),
                        mo2Source.DeploymentOrigins());
                var mainEntries = indexed.Where(e => !direct.Contains(e.Path)).ToArray();
                var directEntries = indexed.Where(e => direct.Contains(e.Path)).ToArray();
                string directName = Path.GetFileNameWithoutExtension(zipName) + "_DIRECT.zip";
                var archives = new List<(string Name, string Target, IndexedFile[] Entries)>();
                if (mainEntries.Length > 0)
                    archives.Add((zipName, mo2Source is null ? "DIRECT_OR_VORTEX" : "MO2", mainEntries));
                if (directEntries.Length > 0)
                {
                    archives.Add((directName, "DIRECT", directEntries));
                    directFinal = Path.Combine(finalFolder, directName);
                    if (mainEntries.Length == 0) final = directFinal;
                }
                // The union is the original validated staged output; never
                // split the native DLL/data pair or publish overlapping paths.
                CombinedPassOutputInspector.VerifyNativePair(indexed.Select(e => e.Path)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase));
                if (controllerIncluded && (indexed.Count(e => ControllerPayload.IsPath(e.Path)) != 2 ||
                    !archives.Any(a => a.Entries.Count(e => ControllerPayload.IsPath(e.Path)) == 2)))
                    throw new InvalidDataException("GCO_REQUIRED_CONTROLLER_PAYLOAD_MISSING_OR_SPLIT");
                int written = 0;
                foreach (var publication in archives)
                {
                    string pending = Path.Combine(stagedFolder, publication.Name);
                    using (var archive = ZipFile.Open(pending, ZipArchiveMode.Create))
                    {
                        foreach (var entry in publication.Entries)
                        {
                            token.ThrowIfCancellationRequested();
                            var zip = archive.CreateEntry(entry.Path, CompressionLevel.Optimal);
                            using var input = File.OpenRead(entry.FullName);
                            using var target = zip.Open();
                            input.CopyTo(target);
                            written++;
                            progress?.Report(new(4 * indexed.Count + written,
                                6 * indexed.Count, "GENERATE / WRITING ZIP"));
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    if (CombinedPassOutputInspector.Validate(pending) != publication.Entries.Length)
                        throw new InvalidDataException("GCO_PASS_ARCHIVE_INVENTORY_MISMATCH");
                    // All sidecars stay outside the game-only archives. Both
                    // destinations share one capture, generation and atomic publication.
                    string manifest = pending + ".ownership.json";
                    File.WriteAllText(manifest, JsonSerializer.Serialize(new {
                        schemaVersion = "gco.combined-pass.v1",
                        captureSession = sessionId,
                        redscriptSourceStackSha256 = red?.SourceStackSha256 ?? supportSource,
                        redscriptUnavailable = refusal,
                        cetFiles, redscriptFiles = redFiles,
                        cetTransforms = cetResult.OptimizationTransformCount,
                        cetOptimizedMods = cetResult.OptimizedModNames,
                        controllerPayloadIncluded = publication.Entries.Any(e => ControllerPayload.IsPath(e.Path)),
                        nativeRuntimeReplacement = cetResult.NativeReplacement is { } replacement ? new {
                            path = replacement.DllPath,
                            previousSha256 = replacement.InstalledDllSha256,
                            bundledSha256 = replacement.BundledDllSha256,
                            versionOrderingVerified = false
                        } : null,
                        redscriptEdits = red?.AppliedEdits ?? 0,
                        redscriptAppliedRules = (red?.Completed ?? []).Select(rule => new {
                            order = rule.Order, id = rule.Id,
                            rewrittenExpressions = rule.RewrittenExpressions,
                            newFiles = rule.NewFiles,
                            composedFiles = rule.ComposedFiles
                        }).ToArray(),
                        cetSkippedCount = cetResult.SkippedCount,
                        hotscenesEnglishOnly = new
                        {
                            requested = hotscenesEnglishOnly,
                            appliedEdits = cetResult.HotscenesEnglishOnlyEdits
                        },
                        cetSkipDetails = cetResult.SkipDetails.Select(item => new {
                            category = item.Category, type = item.Type,
                            owner = item.Owner, ruleId = item.RuleId,
                            file = item.File, reason = item.Reason
                        }).ToArray(),
                        redscriptSkippedRules = (red?.Skipped ?? []).Select(item => new {
                            order = item.Order, id = item.Id,
                            eligibleCandidates = item.EligibleCandidates,
                            reason = item.Reason
                        }).ToArray(),
                        redscriptDeferredCollisions = red?.DeferredCollisions,
                        experimentalLocationGenerationIncluded = false,
                        officialScc031Passed = false,
                        officialScc031Validation = "CI_ONLY_NOT_RUN_IN_APP",
                        originalFilesUntouched = true,
                        runtimeGameplayValidated = false,
                        deploymentTarget = publication.Target,
                        companionArchives = archives.Where(other => other.Name != publication.Name)
                            .Select(other => other.Name).ToArray(),
                        installRecommendation = publication.Target == "MO2"
                            ? "MO2 separate enabled mod after original source packages; verify winning priority"
                            : publication.Target == "DIRECT"
                                ? "Back up originals; extract this archive directly to the Cyberpunk game folder, not MO2"
                                : "Vortex overlay after originals; manually back up before direct installation",
                        identicalFrameworkFilesOmitted = omitted.Select(e => new {
                            path = e.Path, owner = e.Owner, sha256 = Sha(e.FullName)
                        }).ToArray(),
                        excludedOwners = cetResult.SkipDetails
                            .Where(item => item.Category == "MOD_BLACKLIST" &&
                                !string.IsNullOrWhiteSpace(item.Owner))
                            .Select(item => item.Owner!)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(owner => owner, StringComparer.OrdinalIgnoreCase)
                            .ToArray(),
                        files = publication.Entries.Select(e => new {
                            path = e.Path, owner = e.Owner,
                            optimizedSha256 = Sha(e.FullName),
                            originalSha256 = File.Exists(e.LivePath)
                                ? Sha(e.LivePath) : null
                        }).ToArray()
                    }, new JsonSerializerOptions { WriteIndented = true }),
                    new UTF8Encoding(false));
                    using var reportData = JsonDocument.Parse(File.ReadAllText(manifest));
                    File.WriteAllText(pending + ".report.txt",
                        OptimizationPassTextReport.Render(reportData.RootElement, publication.Name),
                        new UTF8Encoding(false));
                }
                if (written != indexed.Count)
                    throw new InvalidDataException("GCO_PASS_ARCHIVE_INVENTORY_MISMATCH");
                progress?.Report(new(5, 6, "GENERATE / ZIP VERIFIED"));
                token.ThrowIfCancellationRequested();
                // An omitted dependency must still be identical at publication.
                // Source drift must not leave a ZIP with a missing framework.
                if (omitted.Length > 0 && !omittedPaths.IsSubsetOf(
                    FindIdenticalFrameworkFiles(overlay, effectiveGame, frameworkOwner, owners, token)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase)))
                    throw new InvalidDataException("GCO_IDENTICAL_FRAMEWORK_CHANGED_BEFORE_PUBLICATION");
                if (Directory.Exists(finalFolder) || File.Exists(finalFolder))
                    throw new IOException("An optimization pass already has this timestamp.");
                cetResult.NativeReplacement?.VerifyCurrent(effectiveGame);
                RedscriptGenerationPlan.RequireUnchangedSource(effectiveGame, red?.SourceStackSha256 ?? supportSource!);
                mo2Source?.VerifyCurrent(token);
                Directory.Move(stagedFolder, finalFolder);
                progress?.Report(new(6, 6, "GENERATE / ZIP PUBLISHED"));
                return new(final, cetFiles, redFiles, indexed.Count,
                    cetResult.OptimizationTransformCount, red?.AppliedEdits ?? 0)
                {
                    DirectZipPath = directFinal,
                    NativeRuntimeReplacementIncluded = applicable.NativeRuntimeReplacementAvailable,
                    ControllerPayloadIncluded = controllerIncluded,
                    AppliedRedscriptRules = (red?.Completed ?? [])
                        .Select(item => item.Id).Distinct(StringComparer.Ordinal).Count(),
                    GenericRedscriptRules = (red?.Completed ?? [])
                        .Where(item => item.Order <= 10)
                        .Select(item => item.Id).Distinct(StringComparer.Ordinal).Count(),
                    SemanticRedscriptRules = (red?.Completed ?? [])
                        .Where(item => item.Order > 10)
                        .Select(item => item.Id).Distinct(StringComparer.Ordinal).Count(),
                    GenericRedscriptEdits = (red?.Completed ?? [])
                        .Where(item => item.Order <= 10)
                        .Sum(item => item.RewrittenExpressions),
                    SemanticRedscriptEdits = (red?.Completed ?? [])
                        .Where(item => item.Order > 10)
                        .Sum(item => item.RewrittenExpressions),
                    CetSkipped = cetResult.SkippedCount,
                    CetSkipDetails = cetResult.SkipDetails,
                    RedscriptSkipped = red?.Skipped ?? [],
                    HotscenesEnglishOnlyRequested = hotscenesEnglishOnly,
                    HotscenesEnglishOnlyEdits = cetResult.HotscenesEnglishOnlyEdits
                };
            }
            finally
            {
                if (Directory.Exists(stagedFolder))
                    Directory.Delete(stagedFolder, recursive: true);
            }
        }
        finally
        {
            // Never touch game or capture. Failed generation leaves no
            // ZIP and retains source owner evidence for diagnosis.
            if (Directory.Exists(temp))
                try { Directory.Delete(temp, recursive: true); }
                catch (IOException) { /* Failed sandbox cleanup is harmless. */ }
                catch (UnauthorizedAccessException) { }
        }
    }

    private sealed record IndexedFile(string Path, string FullName,
        string LivePath, string Owner);

    private static List<IndexedFile> CollectOutput(string overlay,
        Dictionary<string, string> owners, string game, CancellationToken token)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<IndexedFile>();
        foreach (var file in Directory.EnumerateFiles(overlay, "*",
                     SearchOption.AllDirectories))
        {
            token.ThrowIfCancellationRequested();
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("GCO_PASS_SYMLINK_IN_OUTPUT");
            string rel = Path.GetRelativePath(overlay, file).Replace('\\', '/');
            if (!SafeGamePath(rel) || !paths.Add(rel) ||
                new FileInfo(file).Length == 0 ||
                !owners.TryGetValue(rel, out var owner))
                throw new InvalidDataException("GCO_PASS_UNKNOWN_OR_DUPLICATE_OUTPUT: " + rel);
            string live = Path.GetFullPath(Path.Combine(game,
                rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!Inside(live, game))
                throw new InvalidDataException("GCO_PASS_PATH_ESCAPES_GAME");
            files.Add(new(rel, file, live, owner));
        }
        return files.OrderBy(x => x.Path, StringComparer.Ordinal).ToList();
    }

    // Only the infrastructure explicitly owned and supplied by GCO/CET
    // is eligible. Ordinary mods and the fixed G-GC support payload
    // never participate in this omission policy.
    private static string? FrameworkGroup(string relative)
    {
        if (relative.StartsWith("bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/",
                StringComparison.OrdinalIgnoreCase)) return "0-Engine";
        if (relative.StartsWith("r6/scripts/G-RedRuntime/",
                StringComparison.OrdinalIgnoreCase)) return "G-REDruntime";
        if (CombinedPassOutputInspector.IsNativeRuntimePath(relative)) return "G-NativeRuntime";
        return null;
    }

    internal static string[] FindIdenticalFrameworkFiles(string overlay, string game,
        string frameworkOwner, IReadOnlyDictionary<string, string> owners,
        CancellationToken token)
    {
        var omitted = new List<string>();
        // All required files in a framework group must match. A partial or
        // different installation retains the existing complete owner payload.
        foreach (var group in owners.Keys
            .Select(path => (Path: path, Group: FrameworkGroup(path)))
            .Where(item => item.Group is not null)
            .GroupBy(item => item.Group!, StringComparer.OrdinalIgnoreCase))
        {
            bool exact = true;
            foreach (var item in group)
            {
                token.ThrowIfCancellationRequested();
                string relative = item.Path;
                string local = relative.Replace('/', Path.DirectorySeparatorChar);
                string live = Path.Combine(game, local);
                string staged = Path.Combine(overlay, local);
                if (!SafeGamePath(relative) || !ExactInstalledFile(game, live, staged))
                {
                    exact = false;
                    break;
                }
                // REDscript's owner assembler intentionally preserves
                // installed customized bytes. Do not mistake that copy for
                // proof that the installed framework matches the bundled version.
                if (group.Key == "G-REDruntime" &&
                    !ExactInstalledFile(game, live, Path.Combine(frameworkOwner, local)))
                {
                    exact = false;
                    break;
                }
            }
            if (exact) omitted.AddRange(group.Select(item => item.Path));
        }
        return omitted.OrderBy(path => path, StringComparer.Ordinal).ToArray();
    }

    private static bool ExactInstalledFile(string game, string live, string required)
    {
        try
        {
            if (!Inside(live, game) || !File.Exists(live) || !File.Exists(required))
                return false;
            // Unknown, linked or unreadable paths are not exact proof.
            string fullGame = Path.GetFullPath(game);
            for (string? current = Path.GetFullPath(live);
                 current is not null && !string.Equals(
                     current, fullGame, StringComparison.OrdinalIgnoreCase);
                 current = Path.GetDirectoryName(current))
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    return false;
            }
            if ((File.GetAttributes(required) & FileAttributes.ReparsePoint) != 0)
                return false;
            return new FileInfo(live).Length == new FileInfo(required).Length &&
                Sha(live).Equals(Sha(required), StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool SafeGamePath(string path) =>
        CombinedPassOutputInspector.AllowedRuntimePath(path);

    private static int CopyOwnerZip(string archivePath, string overlay,
        Dictionary<string, string> owners, bool nativeOnly = false)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var entry in archive.Entries)
        {
            string rel = entry.FullName;
            if (ControllerPayload.IsPath(rel) || !SafeGamePath(rel) || !seen.Add(rel) || entry.Length == 0)
                throw new InvalidDataException("GCO_CET_OWNER_ZIP_NOT_GAME_RELATIVE");
            // Native-only pass: keep the exact admitted native pair and
            // required G-GC support, not unrelated fixed Lua/REDscript files.
            if (nativeOnly && !CombinedPassOutputInspector.IsNativeRuntimePath(rel) &&
                !rel.Equals("bin/x64/plugins/cyber_engine_tweaks/mods/G-GC/init.lua",
                    StringComparison.OrdinalIgnoreCase)) continue;
            string to = Path.Combine(overlay, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!Inside(to, overlay) || File.Exists(to))
                throw new InvalidDataException("GCO_CET_PASS_COLLISION");
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            entry.ExtractToFile(to);
            string owner = rel.StartsWith("bin/", StringComparison.OrdinalIgnoreCase)
                ? rel.Split('/')[5] : CombinedPassOutputInspector.IsCanonicalNativePath(rel)
                    ? "G-NativeRuntime" : "G-CET/native";
            owners.Add(rel, owner);
            count++;
        }
        return count;
    }

    private static int CopyScriptPreview(string scripts, string overlay,
        Dictionary<string, string> owners)
    {
        if (!Directory.Exists(scripts)) return 0;
        int count = 0;
        foreach (string file in Directory.EnumerateFiles(scripts, "*.reds",
                     SearchOption.AllDirectories))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("GCO_REDSCRIPT_PREVIEW_LINK");
            string sourceRel = Path.GetRelativePath(scripts, file).Replace('\\', '/');
            string rel = "r6/scripts/" + sourceRel;
            if (!SafeGamePath(rel))
                throw new InvalidDataException("GCO_REDSCRIPT_PREVIEW_UNSAFE_PATH");
            string to = Path.Combine(overlay, rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(to))
                throw new InvalidDataException("GCO_CET_REDSCRIPT_PATH_COLLISION");
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
            owners.Add(rel, "REDscript/" + sourceRel.Split('/')[0]);
            count++;
        }
        return count;
    }

    private static string[] VerifyFrameworkBundle(string ownerRoot)
    {
        string manifest = Path.Combine(Path.GetDirectoryName(ownerRoot)!,
            "source-sha256.json");
        if (!File.Exists(manifest))
            throw new InvalidDataException("GCO_FRAMEWORK_BUNDLE_MANIFEST_MISSING");
        using var document = JsonDocument.Parse(File.ReadAllText(manifest));
        var records = document.RootElement;
        if (records.ValueKind != JsonValueKind.Array ||
            records.GetArrayLength() < 11)
            throw new InvalidDataException("GCO_FRAMEWORK_BUNDLE_MANIFEST_INVALID");
        var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in records.EnumerateArray())
        {
            string rel = item.GetProperty("path").GetString() ?? "";
            string sha = item.GetProperty("sha256").GetString() ?? "";
            if (!rel.StartsWith("r6/scripts/G-RedRuntime/",
                    StringComparison.OrdinalIgnoreCase) ||
                !rel.EndsWith(".reds", StringComparison.OrdinalIgnoreCase) ||
                rel.Contains('\\') || rel.Split('/').Any(x => x is "" or "." or "..") ||
                sha.Length != 64 || !sha.All(Uri.IsHexDigit) ||
                !checkedPaths.Add(rel))
                throw new InvalidDataException("GCO_FRAMEWORK_BUNDLE_PATH_INVALID");
            string path = Path.GetFullPath(Path.Combine(ownerRoot,
                rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!Inside(path, ownerRoot) || !File.Exists(path) ||
                (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                !Sha(path).Equals(sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("GCO_FRAMEWORK_BUNDLE_HASH_MISMATCH");
        }
        string framework = Path.Combine(ownerRoot, "r6", "scripts", "G-RedRuntime");
        if (!Directory.Exists(framework))
            throw new InvalidDataException("GCO_FRAMEWORK_OWNER_SOURCES_MISSING");
        foreach (string source in Directory.EnumerateFiles(framework, "*.reds",
                     SearchOption.AllDirectories))
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0 ||
                !checkedPaths.Contains(Path.GetRelativePath(ownerRoot, source)
                    .Replace('\\', '/')))
                throw new InvalidDataException("GCO_FRAMEWORK_UNMANIFESTED_SOURCE");
        }
        return checkedPaths.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    private static int CopyCompleteFramework(string game, string overlay,
        string ownerRoot, Dictionary<string, string> owners)
    {
        string[] verified = VerifyFrameworkBundle(ownerRoot);
        int added = 0;
        foreach (string rel in verified)
        {
            if (!SafeGamePath(rel))
                throw new InvalidDataException("GCO_FRAMEWORK_SOURCE_PATH");
            string bundled = Path.Combine(ownerRoot,
                rel.Replace('/', Path.DirectorySeparatorChar));
            string live = Path.Combine(game,
                rel.Replace('/', Path.DirectorySeparatorChar));
            string staged = Path.Combine(overlay,
                rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(staged))
            {
                // A real, structurally admitted REDscript edit wins over
                // framework packaging. Never overwrite staged optimizer output.
                continue;
            }
            // The current installed runtime always takes precedence over the
            // bundled reference, including owner-local compatible modifications.
            string source = File.Exists(live) ? live : bundled;
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("GCO_FRAMEWORK_SOURCE_LINK");
            Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
            File.Copy(source, staged);
            owners.Add(rel, "G-REdruntime/framework");
            added++;
        }
        return added;
    }

    private static bool Inside(string path, string root)
    {
        root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        path = Path.GetFullPath(path);
        return path.StartsWith(root + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string Sha(string file) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
}
