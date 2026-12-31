using GTotalOptimizer.Core;

if (args.Length > 0 && args[0] == "--cp25-real-target-admission")
{
    if (args.Length != 5)
        throw new ArgumentException("Usage: --cp25-real-target-admission <package> <official CET ASI> <game> <direct|mo2>");
    Cp25RealTargetAdmissionTests.Run(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length > 0 && args[0] == "--cp25-package-target")
{
    if (args.Length != 1)
        throw new ArgumentException("Usage: --cp25-package-target");
    Cp25PackageTargetTests.Run();
    return;
}

if (args.Length > 0 && args[0] == "--mo2-cross-target-bridge")
{
    Mo2CompanionInstallerTests.RunCrossTarget();
    return;
}

if (args.Length > 0 && args[0] == "--verify-controller-payload")
{
    if (args.Length != 2)
        throw new ArgumentException("Usage: --verify-controller-payload <packaged GCO directory>");
    ControllerPayloadContract.Run(Path.GetFullPath(args[1]));
    return;
}

if (args.Length > 0 && args[0] == "--verify-cp25-bundle")
{
    if (args.Length != 2)
        throw new ArgumentException("Usage: --verify-cp25-bundle <packaged GCO directory>");
    var result = ComponentBundleVerifier.Inspect(args[1]);
    if (!result.Ready)
        throw new InvalidDataException("CP2.5 bundle verification failed: " + result.Detail);
    Console.WriteLine("PASS CP2.5 managed component bundle: " + result.Detail);
    return;
}

// Focused MO2 Stage 1 source/profile contract (no native game or MO2 install claimed).
if (args.Length > 0 && args[0] == "--mo2-profile-contract")
{
    Mo2ProfileSelectionTests.Run();
    Mo2CompanionInstallerTests.Run();
    Mo2CompanionDiscoveryTests.Run();
    Mo2CommandClientTests.Run();
    await Mo2ProfilerOverlayBuilderTests.RunAsync();
    await Mo2PhysicalCetDeploymentTests.RunAsync();
    await Mo2RestoreRuntimeAdditionTests.RunAsync();
    return;
}

// Stage 4: running official MO2 application must actually load the Python
// companion and service a signed read-only request (not a mocked mobase API).
if (args.Length > 0 && args[0] == "--mo2-real-companion-probe")
{
    if (args.Length != 5)
        throw new ArgumentException("Usage: --mo2-real-companion-probe <MO2 application folder> <MO2 instance> <fake test game> <current profile>");
    await Mo2RealCompanionProbeTests.RunAsync(args[1], args[2], args[3], args[4]);
    return;
}

// Stage 3: real source-owner managers, not simulated output.
if (args.Length > 0 && args[0] == "--mo2-real-owner-overlay")
{
    if (args.Length is not (3 or 4 or 5))
        throw new ArgumentException("Usage: --mo2-real-owner-overlay <verified GCO package root> <official CET ASI> [historical 0-Engine source directory] [namespaced-complete|namespaced-worker-missing|original-adaptive|legacy-integrated|legacy-worker-missing]");
    await Mo2RealOwnerOverlayTests.RunAsync(
        args[1], args[2], args.Length >= 4 ? args[3] : null,
        args.Length == 5 ? args[4] : "namespaced-complete");
    return;
}

// CI: inspect the actual ordered, real-source REDscript output archive through
// the same final ZIP validator used by GCO, not a separate path heuristic.
if (args.Length > 0 && args[0] == "--verify-combined-archive")
{
    if (args.Length != 3 || !int.TryParse(args[2], out int expected) || expected < 1)
        throw new ArgumentException("Usage: --verify-combined-archive <game-relative ZIP> <expected generated files>");
    int count = CombinedPassOutputInspector.Validate(args[1]);
    if (count != expected)
        throw new InvalidDataException("GCO_COMBINED_REAL_SOURCE_FILE_COUNT_MISMATCH");
    Console.WriteLine("PASS GCO exact real generated REDscript ZIP topology: files=" + count +
        " runtimeOnly=true sourcesCompiledSeparately=true");
    return;
}

// GCO profiler reporting: the source owners' real CET/GRSP report engines
// and GCO's genuine PresentMon chronology, independent of optimization.
if (args.Length > 0 && args[0] == "--stage5-profiler-report")
{
    if (args.Length != 4)
        throw new ArgumentException("Usage: --stage5-profiler-report <GCO package> <test game> <collected session ID>");
    if (GcoProfilerReportService.HasCurrentReport(args[1], args[3]))
        throw new InvalidDataException("LEGACY_REPORT_MUST_NOT_SATISFY_CONTINUE");
    var output = await GcoProfilerReportService.GenerateAsync(args[1], args[2], args[3]);
    if (!GcoProfilerReportService.HasCurrentReport(args[1], args[3]))
        throw new InvalidDataException("REGENERATED_REPORT_MUST_SATISFY_CONTINUE");
    using var report = System.Text.Json.JsonDocument.Parse(File.ReadAllText(output.JsonPath));
    var evidence = report.RootElement.GetProperty("frameEvidence");
    if (evidence.GetProperty("provider").GetString() != "PRESENTMON_2_6" ||
        report.RootElement.GetProperty("presentMonFrameCount").GetInt32() != output.PresentMonFrames ||
        output.PresentMonFrames < 2 || output.CetWindowCount < 1 ||
        output.RedscriptFrameCount < 1)
        throw new InvalidDataException("GCO consolidated profiler report lacks real three-source measurements.");
    // Owner frame metadata and resolver handoffs are not report prerequisites.
    // The verified GCO chronology above comes directly from the sealed raw capture.
    if (report.RootElement.TryGetProperty("cetResolverInput", out _))
        throw new InvalidDataException("GCO report must not depend on Resolver handoff data.");
    // Retain main's independent native-CSV cost and call-frequency rankings,
    // where both owners supplied the requisite source evidence.
    var nativeRanks = report.RootElement.GetProperty("rankings");
    if (nativeRanks.ValueKind == System.Text.Json.JsonValueKind.Object)
    {
        foreach (var section in new[] {
            "cetMods", "cetCallbacks", "redscriptMods", "redscriptFunctions"
        })
        {
            var domain = nativeRanks.GetProperty(section);
            foreach (var ordering in new[] { "byWork", "byFrequency" })
            {
                var entries = domain.GetProperty(ordering).EnumerateArray().ToArray();
                if (entries.Length is < 1 or > 15)
                    throw new InvalidDataException("GCO source-owned ranking missing/uncapped: " +
                        section + "/" + ordering);
                var sortKey = ordering == "byWork" ? "exclusiveMsPerSec" : "callsPerSec";
                var previous = double.PositiveInfinity;
                foreach (var entry in entries)
                {
                    var score = entry.GetProperty(sortKey).GetDouble();
                    if (!double.IsFinite(score) || score < 0 ||
                        score > previous + 0.000001 ||
                        string.IsNullOrWhiteSpace(entry.GetProperty("owner").GetString()))
                        throw new InvalidDataException("GCO source-owned ranking misordered: " +
                            section + "/" + ordering);
                    previous = score;
                }
            }
        }
    }
    var html = File.ReadAllText(output.HtmlPath);
    if (nativeRanks.ValueKind == System.Text.Json.JsonValueKind.Object &&
        (!html.Contains("Source-owned hotspot rankings", StringComparison.Ordinal) ||
         !html.Contains("Most frequent callbacks/functions", StringComparison.Ordinal)))
        throw new InvalidDataException("GCO native source rankings missing from combined HTML");
    if (!html.Contains(report.RootElement.GetProperty("cetReport").GetString()!, StringComparison.Ordinal) ||
        !html.Contains(report.RootElement.GetProperty("grspReport").GetString()!, StringComparison.Ordinal) ||
        !html.Contains("presentIntervalMaxMs", StringComparison.Ordinal) ||
        !html.Contains("redscriptExclusiveInstrumentedMs", StringComparison.Ordinal))
        throw new InvalidDataException("Consolidated report is missing source-owned report links or real graph series.");
    // Clicking a ranking zooms an 8-second slice: real observations must not
    // be clipped at the slice boundary, and missing 50ms buckets must be
    // indicated as unknown rather than silently connected or plotted as zero.
    if (!html.Contains("data.slice(Math.max(0,first-1)", StringComparison.Ordinal) ||
        !html.Contains("hadUnobserved||p.timeMs-previous.timeMs>50.001", StringComparison.Ordinal) ||
        !html.Contains("ctx.setLineDash([5,5])", StringComparison.Ordinal) ||
        !html.Contains("unobserved time, not interpolated measurements", StringComparison.Ordinal))
        throw new InvalidDataException(
            "ZOOMED_GRAPH_MUST_PRESERVE_EDGES_AND_DISTINGUISH_UNOBSERVED_BUCKETS");

    // The single canonical capture is retained; no redundant owner folders.
    string reportDirectory = Path.GetDirectoryName(output.HtmlPath)!;
    if (Directory.EnumerateDirectories(reportDirectory).Any())
        throw new InvalidDataException("REPORT_DUPLICATE_OWNER_DIRECTORIES");
    foreach (var (domain, property, name) in new[] {
        ("CET", "cetReport", "CET_Report.html"),
        ("REDscript", "grspReport", "GRSP_Report.html"), ("REDscript", "grspNativeSummary", "GRSP_Summary.json") })
    {
        string original = Path.Combine(CollectedCaptureStore.DomainFolder(args[1], args[3], domain), name);
        string linked = Path.GetFullPath(Path.Combine(reportDirectory, report.RootElement.GetProperty(property).GetString()!));
        string expected = File.Exists(original) ? original : Path.Combine(reportDirectory, name);
        if (!File.Exists(linked) || !linked.Equals(Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("REPORT_CANONICAL_OWNER_LINK: " + name);
        if (File.Exists(original) && File.Exists(Path.Combine(reportDirectory, name)))
            throw new InvalidDataException("REPORT_DUPLICATE_OWNER_FILE: " + name);
    }

    Console.WriteLine("PASS GCO real CET+GRSP+PresentMon profiler report: " +
        "presentFrames=" + output.PresentMonFrames +
        ", cetWindows=" + output.CetWindowCount +
        ", redscriptFrames=" + output.RedscriptFrameCount);
    return;
}

// Stage 4 uses the SAME production GCO service and CET owner's original
// --generate-pass path. Never simulate generated Lua or create a second engine.
if (args.Length > 0 && args[0] is "--stage4-generate" or "--stage4-idempotent")
{
    if (args.Length != 4)
        throw new ArgumentException("Usage: --stage4-generate <GCO package> <test game> <collected session ID>");
    var pass = await new CetReadOnlyAnalysisService().GenerateCetPassAsync(
        args[1], args[2], args[3]);
    var expectedSecond = args[0] == "--stage4-idempotent";
    if (pass.FileCount < 1 || !File.Exists(pass.ZipPath) ||
        (expectedSecond ? pass.TransformCount != 0 : pass.TransformCount < 1))
        throw new InvalidDataException(expectedSecond
            ? "CET owner generated new transforms after its complete first pass."
            : "Existing CET source owner produced no applied optimization pass.");
    // The original CET generator classifies all non-applied outcomes in its
    // companion manifest. The single GCO ZIP must retain those exact reasons
    // and never report an unexplained number of ignored source candidates.
    if (pass.SkipDetails.Length != pass.SkippedCount ||
        pass.SkipDetails.Any(row =>
            string.IsNullOrWhiteSpace(row.Category) ||
            string.IsNullOrWhiteSpace(row.Reason)))
        throw new InvalidDataException(
            "CET_OWNER_SKIPPED_REASONS_NOT_PRESERVED");
    Console.WriteLine((expectedSecond
        ? "PASS Stage 4 completed-source CET second pass:"
        : "PASS Stage 4 CET source-owned generated game-relative ZIP:") +
        " files=" + pass.FileCount + ", transforms=" + pass.TransformCount);
    return;
}

// CI: run the exact Page 2 source-owned CET analysis service on a test
// installation and an indexed, collected capture independent of profiler restoration. No game
// files are modified and --generate-pass is deliberately not available.
if (args.Length > 0 && args[0] == "--stage3-analyze")
{
    if (args.Length != 4)
        throw new ArgumentException("Usage: --stage3-analyze <GCO package> <test game> <collected session ID>");
    var analysis = await new CetReadOnlyAnalysisService().AnalyzeAsync(
        args[1], args[2], args[3]);
    if (analysis.InstalledCetMods < 1 || analysis.MeasuredCallbackFamilies < 1 ||
        analysis.RankedCallbacks < 1 ||
        analysis.RuntimeInterpretation.Length == 0 ||
        analysis.SourceVerification != "CURRENT_SOURCE_READ_ONLY; CAPTURE_SOURCE_IDENTITY_UNVERIFIED")
        throw new InvalidDataException("Actual GCO Page 2 CET analysis contract was not satisfied.");
    Console.WriteLine("PASS Stage 3 read-only collected-session CET analysis: " +
        "current mods=" + analysis.InstalledCetMods +
        ", measured families=" + analysis.MeasuredCallbackFamilies +
        ", ranked=" + analysis.RankedCallbacks +
        ", PresentMon=" + analysis.FrameEvidence +
        ", generation disabled; capture/live-source identity not assumed");
    return;
}

// CI-only bridge exerciser. Use the real GCO production class against
// extracted sealed source evidence, never package test utilities to players.
if (args.Length > 0 && args[0] == "--stage-presentmon")
{
    if (args.Length != 3)
        throw new ArgumentException("Usage: --stage-presentmon <sealedSessionFolder> <stagedCetCaptureFolder>");
    var session = Path.GetFullPath(args[1]);
    var parent = Directory.GetParent(session)?.Parent?.FullName ??
        throw new InvalidDataException("Real GCO capture must be under RESULTS.");
    var index = System.Text.Json.JsonSerializer.Deserialize<CollectedCaptureIndex>(
        File.ReadAllText(Path.Combine(session, "collection.json"))) ??
        throw new InvalidDataException("Collected GCO capture index is empty.");
    // Recover overlap from the actual verified CET and GRSP native F11
    // marker files. Do not use saved timezones or fabricate a capture window.
    var overlap = PresentMonCaptureAlignment.RequireOverlap(parent, index);
    var output = GcoPresentMonFrameEvidence.WriteToStagedCetCapture(
        session, index, overlap, args[2]);
    var derived = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(output));
    var frameCount = derived.RootElement.GetProperty("frames").GetArrayLength();
    if (frameCount < 2 || frameCount != index.PresentMonAlignedFrames)
        throw new InvalidDataException("Derived PresentMon frame count does not match sealed GCO index.");
    Console.WriteLine($"PASS verified GCO PresentMon 2.6 QPC chronology into staged CET capture: frames={frameCount}");
    return;
}

// The optional Hotscenes UI must follow actual installed CET source, never
// an unrelated directory, external mod folder, or prior capture.
{
    string sandbox = Path.Combine(Path.GetTempPath(),
        "gco-hotscenes-visibility-" + Guid.NewGuid().ToString("N"));
    try
    {
        string gameRoot = Path.Combine(sandbox, "Cyberpunk 2077");
        string executable = Path.Combine(gameRoot, "bin", "x64", "Cyberpunk2077.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
        File.WriteAllText(executable, "");
        string cetMods = Path.Combine(gameRoot, "bin", "x64", "plugins",
            "cyber_engine_tweaks", "mods");
        string hotscenes = Path.Combine(cetMods, "hotscenes");
        if (GameInspector.HasInstalledHotscenes(gameRoot))
            throw new InvalidDataException("HOTSCENES_OPTION_SHOWS_WITHOUT_MOD");
        Directory.CreateDirectory(hotscenes);
        if (GameInspector.HasInstalledHotscenes(gameRoot))
            throw new InvalidDataException("HOTSCENES_OPTION_SHOWS_WITHOUT_INIT");
        File.WriteAllText(Path.Combine(hotscenes, "init.lua"), "-- test source");
        if (!GameInspector.HasInstalledHotscenes(gameRoot))
            throw new InvalidDataException("HOTSCENES_OPTION_HIDDEN_WHEN_INSTALLED");
        string external = Path.Combine(sandbox, "external-cet-mods");
        Directory.CreateDirectory(Path.Combine(external, "hotscenes"));
        File.WriteAllText(Path.Combine(external, "hotscenes", "init.lua"), "-- external");
        if (GameInspector.HasInstalledHotscenes(external))
            throw new InvalidDataException("HOTSCENES_OPTION_ACCEPTED_EXTERNAL_SOURCE");
        File.Delete(Path.Combine(hotscenes, "init.lua"));
        if (GameInspector.HasInstalledHotscenes(gameRoot))
            throw new InvalidDataException("HOTSCENES_OPTION_STALE_AFTER_REMOVAL");
    }
    finally
    {
        if (Directory.Exists(sandbox)) Directory.Delete(sandbox, recursive: true);
    }
    Console.WriteLine("PASS Hotscenes checkbox installation-gated from live CET init.lua");
}

// Player-side Hotscenes ENG-only is a source-changing PERSONAL option.
// Test the exact argument builder used by the production owner execution,
// not an example command. Unchecked must never strip localization.
{
    var builder = typeof(CetReadOnlyAnalysisService).GetMethod(
        "BuildGenerateOwnerArguments",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException(
            "CET_HOTSCENES_ENG_ONLY_OWNER_ARGUMENTS_MISSING");
    string[] Args(bool enabled) =>
        ((IReadOnlyList<string>?)builder.Invoke(null,
            ["capture-root", "game-root", "owner-pass.zip", enabled]) ??
            throw new InvalidDataException("CET owner arguments are null")).ToArray();
    var normal = Args(false);
    var english = Args(true);
    if (normal.Contains("--hotscenes-english-only", StringComparer.Ordinal) ||
        normal.Count(x => x == "--generate-pass") != 1 ||
        english.Count(x => x == "--hotscenes-english-only") != 1 ||
        !normal.Concat(["--hotscenes-english-only"])
            .OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(english.OrderBy(x => x, StringComparer.Ordinal)) ||
        normal.Last() != "--json" || english.Last() != "--json")
        throw new InvalidDataException(
            "CET_HOTSCENES_ENG_ONLY_MUST_BE_EXPLICIT_GENERATION_OPT_IN");
}

// Source-only readiness must invoke the same real owner generator even
// when the previous capture had no matching callbacks. Old pinned owner
// payloads without this optional metric remain compatible.
{
    bool Ready(string json)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        return CetReadOnlyAnalysisService.HasOwnerRemainingWork(doc.RootElement);
    }
    const string old="""{"MaterialRemainingCount":0,"GenericResolvedCount":0,"SemanticReadyRuleCount":0}""";
    const string zero="""{"MaterialRemainingCount":0,"GenericResolvedCount":0,"SemanticReadyRuleCount":0,"SourceGenericReadyFileCount":0}""";
    const string source="""{"MaterialRemainingCount":0,"GenericResolvedCount":0,"SemanticReadyRuleCount":0,"SourceGenericReadyFileCount":2}""";
    if(Ready(old)||Ready(zero)||!Ready(source)||
        !Ready(old.Replace("\"GenericResolvedCount\":0","\"GenericResolvedCount\":1"))||
        !Ready(old.Replace("\"MaterialRemainingCount\":0","\"MaterialRemainingCount\":1"))||
        !Ready(old.Replace("\"SemanticReadyRuleCount\":0","\"SemanticReadyRuleCount\":1")))
        throw new InvalidDataException("CET_SOURCE_ONLY_READY_MUST_NOT_SKIP_GENERATION");
    foreach(var invalid in new[]{"-1","null","\"2\""})
    {
        bool refused=false;
        try { Ready(zero.Replace("\"SourceGenericReadyFileCount\":0","\"SourceGenericReadyFileCount\":"+invalid)); }
        catch(InvalidDataException) { refused=true; }
        if(!refused)throw new InvalidDataException("CET_SOURCE_ONLY_INVALID_COUNT_ACCEPTED");
    }
    Console.WriteLine("PASS CET source-only readiness, older owner compatibility and completed-source refusal");
}

// The owner failure must retain the actual cause, not just an exit code.
{
    var extract = typeof(CetReadOnlyAnalysisService).GetMethod(
        "ExtractOwnerError", System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("CET owner diagnostic parser missing");
    string Read(string stderr, string stdout) =>
        (string)extract.Invoke(null, [stderr, stdout])!;
    if (Read("{\"ok\":false,\"error\":\"missing framework module\"}", "") != "missing framework module" ||
        Read("", "{\"ok\":false,\"error\":\"source path missing\"}") != "source path missing" ||
        Read("native host error", "") != "native host error" ||
        Read("", "") != "Owner returned no diagnostic output")
        throw new InvalidDataException("CET_OWNER_DIAGNOSTIC_LOST");
    Console.WriteLine("PASS CET owner failure preserves structured and plain diagnostic causes");
}

// Route only emitted output; physical unrelated mods must not cause a DIRECT ZIP.
{
    const string cet = "bin/x64/plugins/cyber_engine_tweaks/mods/";
    const string red = "r6/scripts/";
    var origins = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
    {
        [cet + "Physical/init.lua"] = false,
        [cet + "Virtual/init.lua"] = true,
        [cet + "Unoptimized/init.lua"] = false,
        [cet + "0-Engine/init.lua"] = false,
        [red + "Virtual/A.reds"] = true,
        [red + "Physical/A.reds"] = false,
        ["red4ext/plugins/G-CET-StaticLocations/GCETStaticLocations.dll"] = false,
        ["red4ext/plugins/G-CET-StaticLocations/G-CET.locations"] = false
    };
    var method = typeof(CombinedOptimizationPassService).Assembly
        .GetType("GTotalOptimizer.Core.Mo2PassDeployment")!
        .GetMethod("DirectPaths", System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic)!;
    HashSet<string> Route(params string[] output) =>
        (HashSet<string>)method.Invoke(null, [output, origins])!;
    if (Route(cet + "Virtual/init.lua", red + "Virtual/A.reds",
            red + "G-RedRuntime/New.reds").Count != 0)
        throw new InvalidDataException("MO2_UNOPTIMIZED_PHYSICAL_OWNER_TRIGGERED_DIRECT");
    string[] expected = [cet + "Physical/init.lua", cet + "Physical/new.lua",
        cet + "0-Engine/modules/new.lua", red + "Physical/A.reds",
        "red4ext/plugins/G-NativeRuntime/G-Engine.dll",
        "red4ext/plugins/G-NativeRuntime/G-Native.locations"];
    if (!Route(expected.Concat([cet + "Virtual/init.lua", red + "Virtual/A.reds"]).ToArray())
            .SetEquals(expected) || !Route(expected).SetEquals(expected))
        throw new InvalidDataException("MO2_OWNER_OR_FRAMEWORK_DEPLOYMENT_INCORRECT");
    origins[cet + "Physical/other.lua"] = true;
    if (Route(cet + "Virtual/init.lua").Count != 0)
        throw new InvalidDataException("MO2_UNRELATED_MIXED_OWNER_BLOCKED");
    try
    {
        Route(cet + "Physical/init.lua");
        throw new Exception("MO2_AMBIGUOUS_OWNER_ACCEPTED");
    }
    catch (System.Reflection.TargetInvocationException ex) when
        (ex.InnerException is InvalidDataException) { }
    Console.WriteLine("PASS MO2 output-only routing: physical/virtual owners, new helpers, framework pairs, unrelated and ambiguous owners");
}

// The shipping generator's actual output path is outside profiler RESULTS.
{
    var method = typeof(CombinedOptimizationPassService).GetMethod(
        "GeneratedPassFolder",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_GENERATED_PASS_OUTPUT_LAYOUT_MISSING");
    string package = Path.Combine(Path.GetTempPath(), "gco-output-contract");
    var fixedTime = new DateTime(2026, 11, 20, 10, 33, 0);
    string actual = (string?)method.Invoke(null, [package, fixedTime]) ??
        throw new InvalidDataException("Generated pass folder missing.");
    if (actual != Path.Combine(Path.GetFullPath(package),
            "generated_optimizations", "pass-20261120_103300"))
        throw new InvalidDataException(
            "GCO_GENERATED_PASS_MUST_BE_TIMESTAMPED_OUTSIDE_PROFILER_RESULTS");

    // ZIP filenames must be sequential across complete historical passes,
    // including the original unnumbered ZIPs. Failed/pending output must not
    // consume numbers, and the original timestamped folder layout stays intact.
    var nextNameMethod = typeof(CombinedOptimizationPassService).GetMethod(
        "NextGeneratedPassZipName",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_NUMBERED_PASS_ZIP_NAMING_MISSING");
    string namingRoot = Path.Combine(Path.GetTempPath(),
        "gco-numbered-passes-" + Guid.NewGuid().ToString("N"));
    const string zipStem = "G-Cyberpunk2077_Optimization_Pass";
    try
    {
        Directory.CreateDirectory(namingRoot);
        string NextName() =>
            (string?)nextNameMethod.Invoke(null, [namingRoot]) ??
            throw new InvalidDataException("GCO_PASS_ZIP_NAME_UNAVAILABLE");
        void Publish(string folder, string name, bool withSidecar)
        {
            string directory = Path.Combine(namingRoot, folder);
            Directory.CreateDirectory(directory);
            string zip = Path.Combine(directory, name);
            using (var archive = System.IO.Compression.ZipFile.Open(
                       zip, System.IO.Compression.ZipArchiveMode.Create))
                archive.CreateEntry("r6/scripts/example.reds");
            if (withSidecar)
                File.WriteAllText(zip + ".ownership.json", "{}");
        }
        if (NextName() != zipStem + "_0001.zip")
            throw new InvalidDataException("GCO_FIRST_PASS_ZIP_NOT_NUMBERED");
        Publish("pass-20261120_100000", zipStem + ".zip", true);
        if (NextName() != zipStem + "_0002.zip")
            throw new InvalidDataException("GCO_LEGACY_PASS_NOT_IN_CHRONOLOGY");
        Publish("pass-20261121_100000", zipStem + "_0002.zip", true);
        Publish("pass-20261122_100000", zipStem + "_0003.zip", false);
        Publish(".pass-pending-reservation", zipStem + "_9999.zip", true);
        if (NextName() != zipStem + "_0003.zip")
            throw new InvalidDataException("GCO_PENDING_OR_INCOMPLETE_PASS_COUNTED");
        Publish("pass-20261123_100000", zipStem + "_0007.zip", true);
        Publish("pass-20261123_100000", zipStem + "_0007_DIRECT.zip", true);
        Publish("pass-20261124_100000", zipStem + "_0008_DIRECT.zip", true);
        if (NextName() != zipStem + "_0009.zip" ||
            !File.Exists(Path.Combine(namingRoot,
                "pass-20261120_100000", zipStem + ".zip")))
            throw new InvalidDataException("GCO_PASS_ZIP_SEQUENCE_REUSED_OR_OVERWROTE");
    }
    finally
    {
        if (Directory.Exists(namingRoot))
            Directory.Delete(namingRoot, recursive: true);
    }

    // BACK/CLOSE must forget only the last-workspace navigation pointer.
    string scratch = Path.Combine(Path.GetTempPath(),
        "gco-reset-" + Guid.NewGuid().ToString("N"));
    try
    {
        string results = Path.Combine(scratch, "RESULTS");
        Directory.CreateDirectory(results);
        string pointer = Path.Combine(results, "GCO-last-restored-session.json");
        string evidence = Path.Combine(results, "GCO-Capture-retained-evidence.txt");
        File.WriteAllText(pointer, "navigation pointer");
        File.WriteAllText(evidence, "sealed capture retained");
        CollectedCaptureStore.ForgetLastRestored(scratch);
        if (File.Exists(pointer) || !File.Exists(evidence))
            throw new InvalidDataException("GCO_RESET_DELETED_PROFILER_RESULTS");
    }
    finally { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
}

// Native-only replacement: verify the package and actual owner archive,
// leave source-transform accounting at zero, preserve the complete pair,
// reject tampering and stale installed bytes, omit unrelated support files.
{
    string scratch = Path.Combine(Path.GetTempPath(), "gco-native-replacement-" + Guid.NewGuid().ToString("N"));
    try
    {
        string game = Path.Combine(scratch, "game");
        string package = Path.Combine(scratch, "package");
        const string dll = "red4ext/plugins/G-NativeRuntime/G-Engine.dll";
        const string data = "red4ext/plugins/G-NativeRuntime/G-Native.locations";
        const string bundled = "components/cet-resolver/app/runtime/native/G-Engine.dll";
        string Put(string root, string rel, string content)
        {
            string path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }
        string installed = Put(game, dll, "old-native");
        string liveData = Put(game, data, "owner-locations");
        string bundle = Put(package, bundled, "new-native");
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            File.ReadAllBytes(bundle))).ToLowerInvariant();
        Put(package, "components/manifest.json", System.Text.Json.JsonSerializer.Serialize(new {
            analysisTools = new[] { new { id = "cet-resolver", nativeSha256 = hash,
                files = new[] { new { path = bundled, sha256 = hash } } } }
        }));
        var type = typeof(CombinedPassAvailability).Assembly.GetType(
            "GTotalOptimizer.Core.NativeRuntimeReplacement", true)!;
        var flags = System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object? Inspect() => type.GetMethod("Inspect", flags)!.Invoke(null, [package, game]);
        void Reject(Action action, string reason)
        {
            try { action(); }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException is InvalidDataException)
            { return; }
            throw new InvalidDataException(reason);
        }
        var update = Inspect() ?? throw new InvalidDataException("NATIVE_ONLY_UPDATE_NOT_DETECTED");
        string ownerZip = Path.Combine(scratch, "owner.zip");
        void WriteOwnerZip(string payload)
        {
            if (File.Exists(ownerZip)) File.Delete(ownerZip);
            using var zip = System.IO.Compression.ZipFile.Open(ownerZip,
                System.IO.Compression.ZipArchiveMode.Create);
            foreach (var entry in new[] { (dll, payload), (data, "owner-locations"),
                ("bin/x64/plugins/cyber_engine_tweaks/mods/G-GC/init.lua", "fixed-support"),
                ("bin/x64/plugins/cyber_engine_tweaks/mods/G-GC/threshold.lua", "legacy-threshold"),
                ("bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/init.lua", "support") })
            {
                using var writer = new StreamWriter(zip.CreateEntry(entry.Item1).Open());
                writer.Write(entry.Item2);
            }
        }
        void VerifyOwner() => type.GetMethod("VerifyOwnerArchive", flags)!.Invoke(update, [ownerZip]);
        WriteOwnerZip("bad-native");
        Reject(VerifyOwner, "NATIVE_ONLY_WRONG_OWNER_DLL_ACCEPTED");
        WriteOwnerZip("new-native");
        VerifyOwner();
        string overlay = Path.Combine(scratch, "overlay");
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var copy = typeof(CombinedOptimizationPassService).GetMethod("CopyOwnerZip", flags)!;
        int copied = (int)copy.Invoke(null, [ownerZip, overlay, owners, true])!;
        const string ggc = "bin/x64/plugins/cyber_engine_tweaks/mods/G-GC/init.lua";
        if (copied != 3 || owners.Count != 3 ||
            !owners.ContainsKey(dll) || !owners.ContainsKey(data) || !owners.ContainsKey(ggc) ||
            File.ReadAllText(Path.Combine(overlay, ggc.Replace('/', Path.DirectorySeparatorChar))) != "fixed-support" ||
            File.Exists(Path.Combine(overlay, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "G-GC", "threshold.lua")) ||
            Directory.Exists(Path.Combine(overlay, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "0-Engine")))
            throw new InvalidDataException("NATIVE_ONLY_PASS_MUST_KEEP_FIXED_SUPPORT_AND_EXCLUDE_UNRELATED_FILES");
        File.WriteAllText(liveData, "changed-location-data");
        Reject(() => type.GetMethod("VerifyCurrent", flags)!.Invoke(update, [game]),
            "NATIVE_ONLY_CHANGED_INSTALLED_PAIR_ACCEPTED");
        File.WriteAllText(liveData, "owner-locations");
        File.WriteAllText(installed, "new-native");
        if (Inspect() is not null)
            throw new InvalidDataException("NATIVE_ONLY_REPEAT_MUST_BE_NO_OP");
        File.WriteAllText(installed, "old-native");
        File.Delete(liveData);
        if (Inspect() is not null)
            throw new InvalidDataException("NATIVE_ONLY_PARTIAL_PAIR_IS_NOT_UPDATE");
        Put(game, data, "owner-locations");
        File.WriteAllText(bundle, "tampered-native");
        Reject(() => { _ = Inspect(); }, "NATIVE_ONLY_UNVERIFIED_BUNDLE_ACCEPTED");
        File.WriteAllText(bundle, "new-native");
        Put(game, "red4ext/plugins/G-CET-StaticLocations/GCETStaticLocations.dll", "legacy");
        Reject(() => { _ = Inspect(); }, "NATIVE_ONLY_CONFLICTING_RUNTIME_ACCEPTED");
        Console.WriteLine("PASS native-only replacement, actual owner pair, no source edits, repeat no-op, drift and package refusal");
    }
    finally { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
}

// Settled incomplete captures can be reset; sealed/complete/unknown evidence cannot.
{
    var idleOwners = new LiveProfilerState("PROFILER_ACTIVE", true, false,
        "INSTALLED_CURRENT", true, false);
    var attempt = new CollectedCaptureIndex(new string('e', 32), @"C:\fixture",
        null, null, null);
    if (!CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt) ||
        !CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners with { CetCaptureReady = true }, attempt) ||
        !CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt with { CollectInvoked = true }) ||
        CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners with {
            CetCaptureReady = true, GrspCaptureReady = true }, attempt) ||
        CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt, true, true) ||
        CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt with { CollectionAttempted = true }) ||
        CaptureAdmissionPolicy.ShouldResetClosedAttempt(null, attempt) ||
        CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, null))
        throw new InvalidDataException("CLOSED_CAPTURE_RESET_EVIDENCE_REGRESSION");
    var directGuidance = UserFacingConsoleText.ResetCaptureGuidance((false, false));
    var mo2Guidance = UserFacingConsoleText.ResetCaptureGuidance((false, false), mo2: true);
    if (!directGuidance.Contains("NO CET capture") ||
        !directGuidance.Contains("NO REDscript capture") ||
        !directGuidance.Contains("without GCO") ||
        !mo2Guidance.Contains("same MO2 instance/profile"))
        throw new InvalidDataException("CLOSED_CAPTURE_RESET_GUIDANCE_REGRESSION");
    Console.WriteLine("PASS closed capture reset protects sealed and unknown evidence");
}

// Only source-changing transforms count as new optimization work.
// G-GC is support-only, including first delivery and recognized runtime
// migration. No installed state can authorize a support-only ZIP.
{
    var classify = typeof(CetReadOnlyAnalysisService).GetMethod(
        "CountOptimizationTransforms",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("CET_MISSING_REAL_OPTIMIZATION_CLASSIFIER");

    int Count(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return (int?)classify.Invoke(null, [document.RootElement]) ??
            throw new InvalidDataException("CET_OWNER_TRANSFORM_COUNT_UNAVAILABLE");
    }

    if (Count("""{"transforms":[{"type":"GC_CONTROLLER"}]}""") != 0 ||
        Count("""{"transforms":[{"type":"GC_CONTROLLER","runtimeUpgrade":false}]}""") != 0 ||
        Count("""{"transforms":[{"type":"GC_CONTROLLER","runtimeUpgrade":"true"}]}""") != 0 ||
        Count("""{"transforms":[{"type":"GC_CONTROLLER","runtimeUpgrade":true}]}""") != 0 ||
        Count("""{"transforms":[{"type":"GC_CONTROLLER","runtimeUpgrade":true,"supportOnly":true},{"type":"SEMANTIC_RULE"}]}""") != 1 ||
        Count("""{"transforms":[{"type":"GC_CONTROLLER","supportOnly":true}]}""") != 0 ||
        Count("""{"transforms":[{"type":"PERSONAL_HOTSCENES_ENGLISH_ONLY"}]}""") != 1 ||
        new CombinedPassAvailability(0, 0, []).HasNewOptimizations ||
        !new CombinedPassAvailability(1, 0, []).HasNewOptimizations ||
        !new CombinedPassAvailability(0, 1, []).HasNewOptimizations ||
        !(new CombinedPassAvailability(0, 0, []) { NativeRuntimeReplacementAvailable = true }).HasNewOptimizations)
        throw new InvalidDataException("GCO_GENERATE_MUST_REFUSE_SUPPORT_ONLY_SECOND_PASS");

    var countRed = typeof(CombinedPassAvailability).GetMethod(
        "CountCompletedRedscriptOptimizations",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_MISSING_REDSCRIPT_PREVIEW_COUNTER");
    int CountRed(GRedscript.Resolver.RedscriptGenerationPlan.OutputItem[] items) =>
        (int)countRed.Invoke(null, [items])!;
    if (CountRed([]) != 0 ||
        CountRed([new(11, "one", 3, 1, 0, []),
                  new(11, "one", 2, 0, 1, []),
                  new(12, "two", 8, 1, 0, [])]) != 2)
        throw new InvalidDataException("GCO_REDSCRIPT_PREVIEW_COUNT_MUST_COUNT_APPLIED_RULES");

    // Panel "mods with optimizations" counts distinct real modified owners,
    // never the number of transforms, rule families, or support-only files.
    var cetModsMethod = typeof(CetReadOnlyAnalysisService).GetMethod(
        "CountOptimizedSourceMods",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_CET_MOD_COUNT_SOURCE_NOT_PRESENT");
    string[] CetModNames(string manifest)
    {
        using var document = System.Text.Json.JsonDocument.Parse(manifest);
        return (string[]?)cetModsMethod.Invoke(null, [document.RootElement]) ??
            throw new InvalidDataException("GCO_CET_MOD_COUNT_UNAVAILABLE");
    }
    var cetMods = CetModNames("""
        {"files":[
          {"path":"ModA/init.lua","appliedTransforms":20},
          {"path":"ModA/modules/logic.lua","appliedTransforms":6},
          {"path":"ModB/init.lua","appliedTransforms":1},
          {"path":"0-Engine/init.lua","appliedTransforms":0},
          {"path":"G-GC/init.lua","appliedTransforms":0}
        ]}
        """);
    if (cetMods.Length != 2 ||
        !cetMods.Contains("ModA") || !cetMods.Contains("ModB") ||
        CetModNames("""{"files":[{"path":"G-GC/init.lua","appliedTransforms":0}]}""").Length != 0)
        throw new InvalidDataException("GCO_CET_MOD_COUNT_WRONGLY_COUNTS_TRANSFORMS_OR_SUPPORT");
    bool refusedBadOwnerPath = false;
    try { CetModNames("""{"files":[{"path":"../ModA/init.lua","appliedTransforms":3}]}"""); }
    catch (System.Reflection.TargetInvocationException ex)
        when (ex.InnerException is InvalidDataException)
    { refusedBadOwnerPath = true; }
    if (!refusedBadOwnerPath)
        throw new InvalidDataException("GCO_CET_INVALID_MOD_SOURCE_PATH_WAS_COUNTED");

    var redOwnersMethod = typeof(CombinedOptimizationPassService).GetMethod(
        "DistinctRedscriptSourceModNames",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_REDSCRIPT_MOD_COUNT_SOURCE_NOT_PRESENT");
    string[] RedModNames(string[] sourceFiles) =>
        (string[]?)redOwnersMethod.Invoke(null, [sourceFiles]) ??
        throw new InvalidDataException("GCO_REDSCRIPT_MOD_COUNT_UNAVAILABLE");
    var redOwners = RedModNames([
        "Dark Future/UI/first.reds", "Dark Future/Gameplay/second.reds",
        "OtherMod/core.reds", "loose.reds"]);
    if (redOwners.Length != 3 ||
        !redOwners.Contains("Dark Future") || !redOwners.Contains("OtherMod") ||
        !redOwners.Contains("(root)/loose.reds"))
        throw new InvalidDataException("GCO_REDSCRIPT_MOD_COUNT_MISTOOK_FILES_FOR_OWNERS");

    // This is a GRSP native callback family measurement, not the ten
    // configured generic generator families or the edit count.
    var familiesMethod = typeof(CombinedOptimizationPassService).GetMethod(
        "ReadMeasuredRedscriptCallbackFamilies",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_MEASURED_REDSCRIPT_CALLBACK_FAMILIES_MISSING");
    string familyFixture = Path.Combine(Path.GetTempPath(),
        "gco-red-families-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        File.WriteAllText(familyFixture, """
          {"rawTables":{"Developer/RSP_CallbackPressure.csv":{"rows":[
            {"callback_family":"INPUT_ACTION"},
            {"callback_family":"UPDATE_REFRESH"},
            {"callback_family":"UPDATE_REFRESH"}
          ]}}}
          """);
        var found = (int?)familiesMethod.Invoke(null, [familyFixture]);
        if (found != 2)
            throw new InvalidDataException("GCO_REDSCRIPT_FAMILIES_MISTAKEN_FOR_GENERATOR_FAMILIES");
        File.WriteAllText(familyFixture, """{"rawTables":{}}""");
        var absent = (int?)familiesMethod.Invoke(null, [familyFixture]);
        if (absent is not null)
            throw new InvalidDataException("GCO_REDSCRIPT_UNKNOWN_FAMILIES_FABRICATED_AS_ZERO");
    }
    finally { if (File.Exists(familyFixture)) File.Delete(familyFixture); }

    bool malformedRefused = false;
    try { _ = Count("""{"transforms":[{"unexpected":"no-type"}]}"""); }
    catch (System.Reflection.TargetInvocationException ex)
        when (ex.InnerException is InvalidDataException)
    { malformedRefused = true; }
    if (!malformedRefused)
        throw new InvalidDataException("GCO_OWNER_TRANSFORM_MANIFEST_TAMPER_NOT_REFUSED");
}

var checks = 0;
void Require(bool valid, string message)
{
    checks++;
    if (!valid) throw new Exception("FAIL " + message);
}

// Every substantive pass packages the FULL verified runtime framework.
// A user's installed compatible/custom source takes precedence, and the
// authoritative bundle refuses extra unmanifested or tampered source.
{
    var copy = typeof(CombinedOptimizationPassService).GetMethod(
        "CopyCompleteFramework",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_COMPLETE_FRAMEWORK_STAGER_MISSING");
    var sandbox = Path.Combine(Path.GetTempPath(),
        "gco-runtime-complete-contract-" + Guid.NewGuid().ToString("N"));
    try
    {
        string owner = Path.Combine(sandbox, "components", "redruntime", "owner");
        string game = Path.Combine(sandbox, "game");
        string overlay = Path.Combine(sandbox, "overlay");
        var sources = new List<(string Relative, string Content)>();
        var manifest = new List<object>();
        for (int i = 0; i < 11; i++)
        {
            string relative = $"r6/scripts/G-RedRuntime/Test/Source{i:D2}.reds";
            string content = $"owner original {i}";
            string actual = Path.Combine(owner,
                relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(actual)!);
            File.WriteAllText(actual, content);
            manifest.Add(new {
                path = relative,
                sha256 = Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(content)))
            });
            sources.Add((relative, content));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(owner)!);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(owner)!,
            "source-sha256.json"), System.Text.Json.JsonSerializer.Serialize(manifest));

        var customized = Path.Combine(game,
            sources[0].Relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(customized)!);
        File.WriteAllText(customized, "player current custom bytes");
        var indexed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int count = (int)(copy.Invoke(null, [game, overlay, owner, indexed]) ??
            throw new InvalidDataException("GCO_FRAMEWORK_COPY_RETURNED_NULL"));
        Require(count == sources.Count && indexed.Count == sources.Count,
            "every runtime owner source is staged into a genuine pass");
        foreach (var (relative, content) in sources)
        {
            string delivered = Path.Combine(overlay,
                relative.Replace('/', Path.DirectorySeparatorChar));
            Require(indexed.ContainsKey(relative) && File.Exists(delivered) &&
                    File.ReadAllText(delivered) ==
                        (relative == sources[0].Relative
                            ? "player current custom bytes" : content),
                "runtime owner stages all source and preserves installed bytes: " + relative);
        }

        // No hand-added/unmanifested generated source may enter the ZIP.
        var stray = Path.Combine(owner, "r6", "scripts",
            "G-RedRuntime", "Test", "Unmanifested.reds");
        File.WriteAllText(stray, "unknown");
        bool refused = false;
        try { copy.Invoke(null, [game, Path.Combine(sandbox, "extra"), owner,
                new Dictionary<string, string>()]); }
        catch (System.Reflection.TargetInvocationException ex)
            when (ex.InnerException is InvalidDataException) { refused = true; }
        Require(refused, "unknown framework source is refused before packaging");
        File.Delete(stray);

        // A bad package hash must never be masked by an installed copy.
        File.AppendAllText(Path.Combine(owner,
            sources[1].Relative.Replace('/', Path.DirectorySeparatorChar)), "tamper");
        refused = false;
        try { copy.Invoke(null, [game, Path.Combine(sandbox, "tampered"), owner,
                new Dictionary<string, string>()]); }
        catch (System.Reflection.TargetInvocationException ex)
            when (ex.InnerException is InvalidDataException) { refused = true; }
        Require(refused, "tampered bundled framework refuses even with existing source");
    }
    finally { if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true); }
}

// Framework omission happens after complete owner staging and excludes
// only exact complete framework payloads, never fixed G-GC support or mods.
{
    var find = typeof(CombinedOptimizationPassService).GetMethod(
        "FindIdenticalFrameworkFiles",
        System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic) ??
        throw new InvalidDataException("GCO_FRAMEWORK_OMISSION_MISSING");
    string sandbox = Path.Combine(Path.GetTempPath(), "gco-omit-" + Guid.NewGuid().ToString("N"));
    try
    {
        string game = Path.Combine(sandbox, "game");
        string overlay = Path.Combine(sandbox, "overlay");
        string owner = Path.Combine(sandbox, "owner");
        const string cet = "bin/x64/plugins/cyber_engine_tweaks/mods/";
        const string red = "r6/scripts/G-RedRuntime/";
        const string native = "red4ext/plugins/G-CET-StaticLocations/";
        string[] paths = [cet + "0-Engine/init.lua", cet + "0-Engine/core.lua",
            red + "Core.reds", red + "Cache.reds", native + "GCETStaticLocations.dll",
            native + "G-CET.locations", cet + "G-GC/init.lua", cet + "SomeMod/init.lua"];
        var owners = paths.ToDictionary(p => p, p => "owner", StringComparer.OrdinalIgnoreCase);
        string At(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        void Write(string root, string path, string bytes)
        {
            string file = At(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, bytes);
        }
        foreach (string path in paths)
        {
            Write(game, path, "exact payload");
            Write(overlay, path, "exact payload");
            if (path.StartsWith(red)) Write(owner, path, "exact payload");
        }
        string[] Omitted() => (string[])find.Invoke(null,
            [overlay, game, owner, owners, CancellationToken.None])!;
        Require(Omitted().ToHashSet().SetEquals(paths.Take(6)),
            "only complete identical framework groups omitted; G-GC and ordinary mods retained");
        // Equal byte length but different bytes must not pass SHA matching.
        Write(game, paths[0], "other payload");
        File.Delete(At(game, paths[4]));
        Require(Omitted().ToHashSet().SetEquals(paths.Skip(2).Take(2)),
            "different or missing framework file keeps its complete group");
        Write(game, paths[2], "custom live");
        Write(overlay, paths[2], "custom live");
        Require(Omitted().Length == 0,
            "installed custom source copied into staging is not proof of bundled framework identity");
        Write(game, paths[0], "exact payload");
        Write(game, paths[4], "exact payload");
        Write(game, paths[2], "exact payload");
        Write(overlay, paths[2], "new optimization");
        Require(Omitted().ToHashSet().SetEquals(new[] {paths[0], paths[1], paths[4], paths[5]}),
            "a newly optimized framework file keeps the framework group");
        Require(File.ReadAllText(At(game, paths[2])) == "exact payload",
            "framework comparison never modifies live files");
        // Same existing atomic omission rule for the renamed owner pair.
        var canonical = new[] {
            "red4ext/plugins/G-NativeRuntime/G-Engine.dll",
            "red4ext/plugins/G-NativeRuntime/G-Native.locations"
        };
        foreach (string path in canonical)
        {
            Write(game, path, "canonical payload");
            Write(overlay, path, "canonical payload");
        }
        var canonicalOwners = canonical.ToDictionary(path => path, path => "G-NativeRuntime",
            StringComparer.OrdinalIgnoreCase);
        string[] CanonicalOmitted() => (string[])find.Invoke(null,
            [overlay, game, owner, canonicalOwners, CancellationToken.None])!;
        Require(CanonicalOmitted().ToHashSet().SetEquals(canonical),
            "renamed native owner pair omitted together only when both match");
        File.Delete(At(game, canonical[1]));
        Require(CanonicalOmitted().Length == 0,
            "missing renamed native companion retains complete owner pair");
    }
    finally { if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true); }
}

var root = Path.Combine(Path.GetTempPath(), "GTotal-Contract-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(root);

    // Combined CET+REDscript game ZIP: enforce actual archived entries,
    // not only the list used by the application before ZipFile.Create.
    string CreateGamePassZip(string id, params string[] entries)
    {
        string file = Path.Combine(root, "combined-" + id + ".zip");
        using var zip = System.IO.Compression.ZipFile.Open(
            file, System.IO.Compression.ZipArchiveMode.Create);
        foreach (string path in entries)
        {
            var entry = zip.CreateEntry(path);
            using var writer = new StreamWriter(entry.Open());
            writer.Write("runtime");
        }
        return file;
    }
    var safePass = CreateGamePassZip("good",
        "bin/x64/plugins/cyber_engine_tweaks/mods/ModA/init.lua",
        "r6/scripts/IndependentOwner/optimized.reds",
        "red4ext/plugins/G-CET-StaticLocations/G-CET.locations",
        "red4ext/plugins/G-CET-StaticLocations/GCETStaticLocations.dll");
    Require(CombinedPassOutputInspector.Validate(safePass) == 4,
        "one combined game-only ZIP accepts CET Lua, REDscript and native locations");
    const string modernDll="red4ext/plugins/G-NativeRuntime/G-Engine.dll";
    const string modernData="red4ext/plugins/G-NativeRuntime/G-Native.locations";
    const string oldDll="red4ext/plugins/G-CET-StaticLocations/GCETStaticLocations.dll";
    const string oldData="red4ext/plugins/G-CET-StaticLocations/G-CET.locations";
    Require(CombinedPassOutputInspector.Validate(CreateGamePassZip("canonical",modernDll,modernData))==2,
        "canonical native runtime pair accepted");
    foreach(var (name,entries) in new (string,string[])[]{
        ("mixed-native-pairs",[modernDll,modernData,oldDll,oldData]),
        ("mismatched-native-pair",[modernDll,oldData]),
        ("incomplete-native-pair",[modernDll]),
        ("foreign-native-dll",[modernDll,modernData,"red4ext/plugins/G-NativeRuntime/unrelated.dll"]),
        ("native-probe",[modernDll,modernData,"red4ext/plugins/G-NativeRuntime/G-Native.smoke-probe"])
    })
    {
        bool rejected=false;
        try { CombinedPassOutputInspector.Validate(CreateGamePassZip(name,entries)); }
        catch(InvalidDataException){rejected=true;}
        Require(rejected,"native ownership contract refuses "+name);
    }
    foreach (var (id, path) in new[] {
        ("escape", "r6/scripts/../secrets.reds"),
        ("profiler", "bin/x64/plugins/cyber_engine_tweaks/mods/CETProfilerControls/init.lua"),
        ("binary", "r6/scripts/Owner/scc_lib.dll"),
        ("report", "r6/scripts/Owner/RSP_CallSites.csv"),
        ("compiler", "components/redscript-compiler/scc_lib.dll"),
        ("docs", "r6/scripts/Owner/README.md"),
        ("experimental-adapter", "r6/scripts/DrugDealer/GCO_NativeLocation_DrugDealer.reds"),
        ("experimental-backend", "r6/scripts/G-RedRuntime/Native/GCETNativeLocationBackend.reds")
    })
    {
        string bad = CreateGamePassZip(id, path);
        bool refused = false;
        try { CombinedPassOutputInspector.Validate(bad); }
        catch (InvalidDataException) { refused = true; }
        Require(refused, "combined game ZIP refuses " + id);
    }
    string duplicate = CreateGamePassZip("duplicate",
        "r6/scripts/Owner/same.reds", "r6/scripts/owner/SAME.reds");
    bool duplicateRefused = false;
    try { CombinedPassOutputInspector.Validate(duplicate); }
    catch (InvalidDataException) { duplicateRefused = true; }
    Require(duplicateRefused, "case-insensitive duplicate generated owners refuse");

    // GCO Stage 2: numerical, read-only PresentMon -> CET frame chronology.
    // QPC anchors are artificial but independent, 1000ms per million ticks.
    var pmFixture = Path.Combine(root, "sealed-capture", "PresentMon");
    Directory.CreateDirectory(pmFixture);
    var stage2PmCsv = Path.Combine(pmFixture, "PresentMon.csv");
    const string pmHeader = "Application,CPUStartQPC,TimeInQPC,MsBetweenPresents,MsCPUBusy,MsGPUBusy,MsGPUTime";
    var pmRows = new[]
    {
        "Cyberpunk2077.exe,1200000,1216000,16,5.25,4,6",
        "Cyberpunk2077.exe,1216000,1249000,33,11,18,20",
        "Cyberpunk2077.exe,1249000,1265000,16,7,9,",
    };
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. pmRows]);
    CollectedCaptureIndex MakePmIndex(int rows = 3) => new(
        "00000000000000000000000000000001", root,
        new CollectedOwner("cet.zip", []),
        new CollectedOwner("red.zip", []), stage2PmCsv,
        FrameTimeEvidence: new CollectedFile(
            "PresentMon/PresentMon.csv",
            new FileInfo(stage2PmCsv).Length,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(stage2PmCsv)))),
        PresentMonOverlapStartUnixMs: 1_800_000_000_190,
        PresentMonOverlapEndUnixMs: 1_800_000_000_810,
        PresentMonAlignedFrames: rows);
    var pmOverlap = new NativeCaptureWindow(
        1_800_000_000_190, 1_800_000_000_810,
        GrspStartQpc: 1_000_000, GrspStopQpc: 2_000_000,
        GrspStartUnixMs: 1_800_000_000_000,
        GrspStopUnixMs: 1_800_000_001_000,
        CetStartUnixMs: 1_800_000_000_100,
        CetStopUnixMs: 1_800_000_000_950);
    var sealedFolder = Path.Combine(root, "sealed-capture");
    var originalPmHash = MakePmIndex().FrameTimeEvidence!.Sha256;
    File.WriteAllLines(stage2PmCsv, [pmHeader, pmRows[0].Replace("5.25", "bad"), .. pmRows.Skip(1)]);
    var missingBusy = GcoPresentMonFrameEvidence.Build(sealedFolder, MakePmIndex(), pmOverlap);
    Require(missingBusy.Frames.Count == 3 && missingBusy.Frames[0].CpuBusyMs is null &&
        missingBusy.Frames[0].GpuBusyMs == 4, "malformed optional busy metric does not discard verified intervals");
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. pmRows]);
    var partialDigest = GcoProfilerDigest.Build(default, System.Text.Json.JsonSerializer.SerializeToElement(new
    {
        health = new { frameQuality = "GOOD", shardMergeOk = true, droppedHotPaths = 8, droppedSpikes = 0 },
        capture = new { p99ScriptMsPerFrame = 12.5 }
    }), [], "[]", [], false, 0, 0, 0);
    Require(partialDigest.RuntimeHtml.Contains("Review capture health") &&
        System.Text.Json.JsonSerializer.Serialize(partialDigest.Data).Contains("12.5"),
        "loss is visible while unaffected report measurements survive");
    var pmChronology = GcoPresentMonFrameEvidence.Build(sealedFolder, MakePmIndex(), pmOverlap);
    Require(pmChronology.SchemaVersion == GcoPresentMonFrameEvidence.ContractVersion &&
        pmChronology.SourceFrameCount == 3 &&
        pmChronology.Frames.Count == 3 &&
        pmChronology.SourceSha256 == originalPmHash &&
        pmChronology.Correlation == "CET_GRSP_F11_INTERSECTION_VERIFIED",
        "GCO PresentMon chronology preserves indexed source identity and exact F11 proof");
    Require(Math.Abs(pmChronology.Frames[0].RelativeStartMs - 100) < 0.001 &&
        Math.Abs(pmChronology.Frames[1].RelativeStartMs - 116) < 0.001 &&
        Math.Abs(pmChronology.Frames[2].RelativeStartMs - 149) < 0.001 &&
        pmChronology.Frames[1].IntervalMs == 33,
        "independent QPC/Unix arithmetic anchors intervals at TimeInQPC, not CPUStartQPC");
    Require(pmChronology.Frames[0].CpuBusyMs == 5.25 &&
        pmChronology.Frames[1].GpuBusyMs == 18 &&
        pmChronology.Frames[2].GpuTimeMs is null,
        "PresentMon true optional CPU busy/GPU busy/time values preserved; missing GPU time is null");
    // Two isolated PresentMon timing anomalies are recorded and excluded only
    // from derived chronology. The source hash and total indexed row count remain exact.
    var malformedPmRows = new[]
    {
        pmRows[0],
        "Cyberpunk2077.exe,1216001,1216000,0,5,4,6",
        "Cyberpunk2077.exe,1249001,1249000,0,5,4,6",
        pmRows[1],
        pmRows[2],
    };
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. malformedPmRows]);
    var malformedPmIndex = MakePmIndex(malformedPmRows.Length);
    var malformedHash = malformedPmIndex.FrameTimeEvidence!.Sha256;
    var resilientChronology = GcoPresentMonFrameEvidence.Build(
        sealedFolder, malformedPmIndex, pmOverlap);
    Require(resilientChronology.SourceFrameCount == 5 &&
        resilientChronology.Frames.Count == 3 &&
        resilientChronology.RejectedFrames.Count == 2 &&
        resilientChronology.RejectedFrames[0].SourceLine == 3 &&
        resilientChronology.RejectedFrames[0].Reasons.SequenceEqual(
            new[] { "ZERO_INTERVAL", "PRESENT_BEFORE_CPU_START", "NON_MONOTONIC_QPC" }) &&
        resilientChronology.RejectedFrames[1].SourceLine == 4 &&
        resilientChronology.RejectedFrames[1].Reasons.SequenceEqual(
            new[] { "ZERO_INTERVAL", "PRESENT_BEFORE_CPU_START" }) &&
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(stage2PmCsv))) == malformedHash,
        "isolated invalid PresentMon rows are logged in derived evidence; original hash and row count are preserved");
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. pmRows]);
    var excessivePmRows = new[]
    {
        pmRows[0],
        "Cyberpunk2077.exe,1200001,1200000,0,5,4,6",
        "Cyberpunk2077.exe,1200001,1200000,0,5,4,6",
        "Cyberpunk2077.exe,1200001,1200000,0,5,4,6",
        pmRows[1],
        pmRows[2],
    };
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. excessivePmRows]);
    RejectPm("more than two invalid PresentMon timing rows fails closed",
        () => GcoPresentMonFrameEvidence.Build(
            sealedFolder, MakePmIndex(excessivePmRows.Length), pmOverlap));
    File.WriteAllLines(stage2PmCsv, [pmHeader, .. pmRows]);
    var pmStaged = Path.Combine(root, "CET-staging");
    var pmContract = GcoPresentMonFrameEvidence.WriteToStagedCetCapture(
        sealedFolder, MakePmIndex(), pmOverlap, pmStaged);
    var pmContractBytes = File.ReadAllBytes(pmContract);
    Require(Path.GetFileName(pmContract) == GcoPresentMonFrameEvidence.ContractFile &&
        File.Exists(stage2PmCsv) && MakePmIndex().FrameTimeEvidence!.Sha256 == originalPmHash &&
        System.Text.Json.JsonDocument.Parse(pmContractBytes).RootElement
            .GetProperty("frames").GetArrayLength() == 3,
        "derived canonical GCO JSON is staged separately; original CSV and indexed SHA256 remain immutable");
    void RejectPm(string why, Action call)
    {
        var rejected = false;
        try { call(); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected, why);
    }
    RejectPm("missing CET F11 anchor fails closed",
        () => GcoPresentMonFrameEvidence.Build(sealedFolder, MakePmIndex(),
            pmOverlap with { CetStartUnixMs = null }));
    RejectPm("invalid GRSP QPC anchor order fails closed",
        () => GcoPresentMonFrameEvidence.Build(sealedFolder, MakePmIndex(),
            pmOverlap with { GrspStopQpc = 0 }));
    RejectPm("forged PresentMon collection index SHA fails closed",
        () => GcoPresentMonFrameEvidence.Build(sealedFolder,
            MakePmIndex() with { FrameTimeEvidence = MakePmIndex().FrameTimeEvidence! with { Sha256 = new string('0', 64) } },
            pmOverlap));
    RejectPm("inconsistent frame overlap index fails closed",
        () => GcoPresentMonFrameEvidence.Build(sealedFolder,
            MakePmIndex() with { PresentMonOverlapStartUnixMs = 1_800_000_000_180 }, pmOverlap));
    RejectPm("short/missing PresentMon frame count fails closed",
        () => GcoPresentMonFrameEvidence.Build(sealedFolder, MakePmIndex(rows: 4), pmOverlap));
    RejectPm("writing chronology into sealed evidence folder refused",
        () => GcoPresentMonFrameEvidence.WriteToStagedCetCapture(
            sealedFolder, MakePmIndex(), pmOverlap, sealedFolder));
    RejectPm("duplicate derived chronology cannot silently overwrite",
        () => GcoPresentMonFrameEvidence.WriteToStagedCetCapture(
            sealedFolder, MakePmIndex(), pmOverlap, pmStaged));
    void ReplacePmAndReject(string replacement, string why)
    {
        File.WriteAllText(stage2PmCsv, replacement);
        RejectPm(why, () => GcoPresentMonFrameEvidence.Build(
            sealedFolder, MakePmIndex(), pmOverlap));
        File.WriteAllLines(stage2PmCsv, [pmHeader, .. pmRows]);
    }
    ReplacePmAndReject("Application,CPUStartDateTime,TimeInQPC,MsBetweenPresents\nCyberpunk2077.exe,2026-11-15 02:00:00,1216000,16\n",
        "unanchorable legacy wall time cannot masquerade as F11 QPC correlation");
    ReplacePmAndReject(pmHeader + "\nCyberpunk2077.exe,1200000,1216000,-1,5,4,6\n" +
        string.Join("\n", pmRows.Skip(1)) + "\n",
        "negative frame interval cannot authorize hitch/G-GC input");
    ReplacePmAndReject(pmHeader + "\nCyberpunk2077.exe,99999999999,99999999999,16,5,4,6\n" +
        string.Join("\n", pmRows.Skip(1)) + "\n",
        "source frame outside F11 overlap rejected even when hashed after alteration");
    Require(MakePmIndex().FrameTimeEvidence!.Sha256 == originalPmHash,
        "malformed PresentMon fixtures never changed original sealed evidence at rest");
    Require(!Mo2FeatureGate.Enabled,
        "initial integrated app never enables MO2 source/install/Resolver mode before lifecycle verification");

    // Focus revalidation of the same verified root must preserve visible
    // workflow states until fresh owner evidence arrives. Different/invalid
    // roots must revoke cached button permissions immediately.
    var verifiedRoot = new GameInspection(true, Array.Empty<ComponentCheck>(),
        @"D:\\Games\\Cyberpunk 2077", SourceKind: SourceKind.GameRoot);
    Require(GameInspector.SameVerifiedGameRoot(verifiedRoot,
            verifiedRoot with { CetModCount = 42 }) &&
        GameInspector.SameVerifiedGameRoot(verifiedRoot,
            verifiedRoot with { GameRoot = @"d:\\games\\CYBERPUNK 2077" }),
        "focus refresh preserves action visuals for the same verified game root");
    Require(!GameInspector.SameVerifiedGameRoot(verifiedRoot,
            verifiedRoot with { GameRoot = @"D:\\Games\\AnotherCyberpunk" }) &&
        !GameInspector.SameVerifiedGameRoot(verifiedRoot,
            verifiedRoot with { IsValidGame = false }) &&
        !GameInspector.SameVerifiedGameRoot(verifiedRoot with { IsValidGame = false },
            verifiedRoot) &&
        !GameInspector.SameVerifiedGameRoot(verifiedRoot,
            verifiedRoot with { GameRoot = null }),
        "changed/invalid/recovered source must revoke stale action permissions");

    Require(SetupCopy.CapFrameXProcess ==
        "PresentMon records without a hotkey; only CET and REDscript use F11.",
        "instructions name CapX process detection exactly");
    Require(SetupCopy.CaptureStartInstruction ==
        "Start Cyberpunk 2077 and load into the world. Press F11 to START; press F11 again to STOP.\r\n" +
        "PresentMon records automatically; CET shows its timer and REDscript uses audio signals.",
        "start/stop capture instructions retain both full lines and sound/timer cues");
    Require(SetupCopy.CaptureStartInstruction.Split("\r\n").Length == 2 &&
        SetupPageLayout.InstructionsHeight == 272 &&
        SetupPageLayout.InstructionLastTextBottom == 261,
        "instructions box expands exactly one row, without compressing existing instructions");
    Require(SetupCopy.StepInstall ==
        "1. INSTALL PROFILERS — CET controls / scheduler + GRSP. Component verification required." &&
        SetupCopy.StepStart == "2. START CYBERPUNK — PresentMon auto-records; CET + REDscript use F11." &&
        SetupCopy.StepCollect ==
        "3. COLLECT RESULTS — Stop PresentMon, copy captures; Continue restores originals.",
        "restore original cyan/gray workflow descriptions next to profiler/key rows");
    Require(SetupCopy.CaptureDetails.Contains("aim for heavy combat") &&
        SetupCopy.CaptureDetails.Contains("If you're having issues getting a longer combat capture, fight police.") &&
        SetupCopy.CaptureDetails.Contains("If you die, stop recording with F11") &&
        SetupCopy.CaptureDetails.Contains("return to this screen") &&
        SetupCopy.CaptureDetails.Contains("Shorter captures also work.") &&
        SetupCopy.CaptureDetails.Split("\r\n").Length == 3,
        "revised combat, death and return instructions preserve three-line layout");

    var unverified = ProfilerSetupView.Unverified();
    Require(unverified.Heading == "PROFILERS NOT INSTALLED" &&
        !unverified.CetInstalled && !unverified.RedscriptInstalled && !unverified.CapXInstalled,
        "no displayed green profiler install check without authoritative payload evidence");
    Require(unverified.CetKeyDisplay.Contains("F11") && unverified.CapXKeyDisplay.Contains("F11") &&
        unverified.SynchronizationWarning is null,
        "unproven keys show proposed F11 preset without asserting detection or false mismatch");
    var synced = new ProfilerSetupView(false, false, false,
        new CaptureKeyCheck("CET", "F11", true, "detected"),
        new CaptureKeyCheck("CapFrameX", "F11", true, "detected"));
    Require(synced.SynchronizationWarning is null && synced.Heading == "PROFILERS NOT INSTALLED",
        "F11 detection is not installation proof");
    var allRequired = synced with { CetInstalled = true, RedscriptInstalled = true };
    Require(allRequired.Heading == "PROFILERS INSTALLED" && !allRequired.CapXInstalled,
        "verified CET and REDscript profilers allow installed heading; optional CapX remains unchecked");
    Require(SetupWorkflowProgress.Resolve(false, false, false, false) ==
        SetupWorkflowStage.Install,
        "page 1 highlights INSTALL when no profiler installation is verified");
    Require(SetupWorkflowProgress.Resolve(true, false, false, false) ==
        SetupWorkflowStage.Install,
        "native installer state alone without an owned session cannot advance the wizard");
    Require(SetupWorkflowProgress.Resolve(false, true, false, false) ==
        SetupWorkflowStage.Install,
        "PresentMon AUTO and a journal alone cannot mark native profilers ready");
    Require(SetupWorkflowProgress.Resolve(true, true, false, false) ==
        SetupWorkflowStage.Capture,
        "after verified CET and REDscript installation, highlight START CAPTURE rather than INSTALL");
    Require(SetupWorkflowProgress.Resolve(true, true, true, false) ==
        SetupWorkflowStage.Collect,
        "when capture is ready, highlight COLLECT RESULTS");
    Require(SetupWorkflowProgress.Resolve(true, true, false, true) ==
        SetupWorkflowStage.Continue,
        "after collection, mark all three workflow steps complete and unlock Continue state");
    Require(SetupWorkflowProgress.Resolve(true, true, true, true) ==
        SetupWorkflowStage.Collect,
        "an uncollected completed domain still makes Collect the current step");
    Require(SetupWorkflowProgress.Resolve(true, false, false, true) ==
        SetupWorkflowStage.Install,
        "stale results without a matching installation journal never advance the wizard");

    var unsynced = allRequired with
    {
        CetKey = new CaptureKeyCheck("CET", "F10", false, "user custom"),
        CapXKey = new CaptureKeyCheck("CapFrameX", "F9", false, "user custom")
    };
    Require(unsynced.SynchronizationWarning?.Contains("CET and CapX keybinds to F11") == true &&
        unsynced.Heading == "PROFILERS INSTALLED",
        "yellow keybind advisory does not falsely uninstall components or block controlled test workflow");
    Require(SetupPageLayout.FitsWithoutScroll(SetupPageLayout.ReferenceClientHeight, mo2: false),
        "Normal setup fits reference window without a scrollbar");
    Require(!Mo2FeatureGate.Enabled &&
        SetupPageLayout.WorkflowHeight(SetupPageLayout.ReferenceClientHeight, mo2: true) <
            SetupPageLayout.MinimumWorkflowHeight,
        "disabled MO2 layout needs its own review before mode is enabled; normal mode is unaffected");
    Require(!SetupPageLayout.FitsWithoutScroll(SetupPageLayout.ReferenceClientHeight - 110, mo2: true),
        "layout contract detects an undersized window instead of claiming no clipping");
    Require(SetupPageLayout.InstructionsHeight - 6 >= SetupPageLayout.InstructionLastTextBottom + 3,
        "the complete three-line capture instructions fit in their non-scrollable section");
    Require(SetupPageLayout.Mo2EngineNoticeTop + 18 <= SetupPageLayout.Mo2ChecksTop,
        "MO2 0-Engine notice is ABOVE all five component checks");
    Require(SetupPageLayout.Mo2ChecksTop + 20 <= SetupPageLayout.Mo2StatusTop,
        "MO2 checks do not overlap the source status");
    Require(SetupPageLayout.Mo2StatusTop + 18 + 4 <= SetupPageLayout.Mo2SourceHeight,
        "MO2 status and the 0-Engine warning remain inside the top box");
    Require(SetupPageLayout.WorkflowHeight(SetupPageLayout.ReferenceClientHeight, false)
        >= SetupPageLayout.MinimumWorkflowHeight,
        "one extra instruction row leaves original three-step box visible without scrolling");
    var absentPresentation = SetupSourcePresentation.ForNormal(GameInspector.Inspect(root), 0);
    Require(absentPresentation.IsWarning && !absentPresentation.ShowEngineLink &&
        !absentPresentation.GamePathConfirmed &&
        absentPresentation.StatusText == "Select the Cyberpunk 2077 Game root - /Cyberpunk2077",
        "missing game root has yellow selection guidance, no dependency link and no verified-game tick");
    Require(!GameInspector.Inspect(root).IsValidGame, "empty folder rejected");
    Directory.CreateDirectory(Path.Combine(root, "bin", "x64"));
    File.WriteAllText(Path.Combine(root, "bin", "x64", "Cyberpunk2077.exe"), "");
    Require(GameInspector.Inspect(root).IsValidGame, "game executable proves candidate root");
    var missingEngineDisplay = SetupSourcePresentation.ForNormal(GameInspector.Inspect(root), 2);
    Require(missingEngineDisplay.IsWarning && missingEngineDisplay.ShowEngineLink &&
        missingEngineDisplay.GamePathConfirmed &&
        missingEngineDisplay.StatusText == "Game found; 0-ENGINE MISSING!!",
        "valid game with missing 0-Engine remains yellow beside Nexus link and confirms game path");

    var initially = GameInspector.Inspect(root).Checks;
    Require(initially.Any(c => c.Name == "REDscript source folder" && c.State == CheckState.Missing),
        "missing redscript not inferred from captures");

    var cet = Path.Combine(root, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "0-Engine");
    Directory.CreateDirectory(cet);
    File.WriteAllText(Path.Combine(cet, "init.lua"), "");
    var red = Path.Combine(root, "r6", "scripts", "G-RedRuntime", "Core");
    Directory.CreateDirectory(red);
    File.WriteAllText(Path.Combine(red, "Runtime.reds"), "");
    var probe = GameInspector.Inspect(root);
    var installedEngineDisplay = SetupSourcePresentation.ForNormal(GameInspector.Inspect(root), 249);
    Require(!installedEngineDisplay.IsWarning && !installedEngineDisplay.ShowEngineLink &&
        installedEngineDisplay.GamePathConfirmed &&
        installedEngineDisplay.StatusText.Contains("249 REDscript mods.", StringComparison.Ordinal),
        "0-Engine present switches normal game status to white with source counts and no warning link");
    Require(probe.Checks.Any(c => c.Name == "0-Engine source" && c.State == CheckState.Unverified),
        "source file detected but not advertised compatible");
    Require(probe.Checks.Any(c => c.Name == "G-REDruntime source" && c.State == CheckState.Unverified),
        "redscript source presence not equated to runtime compatibility");
    // No modules/injector entrypoints are required by GCO preflight.
    // Even a versionless or legacy 0-Engine init.lua admits the profiler;
    // CET Resolver/Generator alone determines injection compatibility.
    var physicalPreflight = FrameworkPreflight.Inspect(root);
    Require(!physicalPreflight.Issues.Any(x => x.Contains("0-Engine", StringComparison.Ordinal)),
        "real physical minimal 0-Engine init.lua passes without a recognizable version");
    File.WriteAllText(Path.Combine(cet, "init.lua"), @"version = ""0.17.2""");
    Require(!FrameworkPreflight.Inspect(root).Issues
        .Any(x => x.Contains("0-Engine", StringComparison.Ordinal)),
        "legacy physical 0-Engine 0.17.2 does not block profiler installation");
    File.WriteAllText(Path.Combine(cet, "init.lua"), @"engineVersion = ""0.18.6""");
    Require(!FrameworkPreflight.Inspect(root).Issues
        .Any(x => x.Contains("0-Engine", StringComparison.Ordinal)),
        "owner-style engineVersion 0.18.6 does not require version parsing");
    File.Delete(Path.Combine(cet, "init.lua"));
    Require(FrameworkPreflight.Inspect(root).Issues
        .Any(x => x.Contains("0-Engine/init.lua", StringComparison.Ordinal)),
        "real physical 0-Engine directory without init.lua is blocked");
    File.WriteAllText(Path.Combine(cet, "init.lua"), "-- restored minimal init");
    Require(!physicalPreflight.Ready &&
        physicalPreflight.Issues.Contains("CET 1.37.1 is missing") &&
        physicalPreflight.Issues.Contains("RED4ext 1.30.0 is missing") &&
        physicalPreflight.Issues.Contains("redscript 0.5.31 is missing"),
        "existing r6/scripts and 0-Engine folder never substitute for installed compatible binaries");


    // REDscript owner counts must not pretend every .reds file is a separate mod.
    Require(RedscriptModCounter.CountPhysical(root) == 1,
        "one framework top-level REDscript folder groups its nested .reds files");
    var extraRed = Path.Combine(root, "r6", "scripts", "AnotherOwner", "some_code.reds");
    Directory.CreateDirectory(Path.GetDirectoryName(extraRed)!);
    File.WriteAllText(extraRed, "mod");
    File.WriteAllText(Path.Combine(root, "r6", "scripts", "standalone.reds"), "root mod");
    Require(RedscriptModCounter.CountPhysical(root) == 3,
        "REDscript count groups top-level folders and standalone files, not raw .reds count");

    Require(BackendResponse.Interpret(BackendKind.Grsp, "{\"ok\":true,\"result\":{}}", 0).Responded,
        "GRSP success schema");
    Require(!BackendResponse.Interpret(BackendKind.Grsp, "{\"ok\":true}", 0).Responded,
        "GRSP missing result refused");
    Require(!BackendResponse.Interpret(BackendKind.Grsp, "{\"ok\":false,\"error\":\"unsafe\"}", 0).Responded,
        "GRSP error propagated");
    Require(BackendResponse.Interpret(BackendKind.Cet, "{\"state\":\"notInstalled\"}", 0).Responded,
        "CET status schema distinct from GRSP");
    Require(!BackendResponse.Interpret(BackendKind.Cet, "{broken", 0).Responded,
        "malformed JSON rejected");
    Require(!BackendResponse.Interpret(BackendKind.Cet, "{\"ok\":true}", 2).Responded,
        "nonzero exit rejected");
    Require(!BackendResponse.Interpret(BackendKind.Cet, "{\"ok\":\"false\"}", 0).Responded,
        "nonboolean success rejected");


    // The selected source must be the actual physical game tree or an explicit source-only folder.
    var modsRoot = Path.Combine(root, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods");
    var live = GameInspector.Inspect(modsRoot);
    Require(live.IsValidGame && live.SourceKind == SourceKind.LiveCetMods, "live CET mods path resolves matching physical game root");
    Require(live.CetModCount == 1, "only immediate mod folders with init.lua count as installed CET owners");
    var noInit = Path.Combine(modsRoot, "orphan");
    Directory.CreateDirectory(noInit);
    Require(GameInspector.CountCetMods(modsRoot) == 1, "directory without init.lua is not installed mod");

    var separate = Path.Combine(root, "MO2", "active-mods");
    var externalMod = Path.Combine(separate, "authorMod");
    Directory.CreateDirectory(externalMod);
    File.WriteAllText(Path.Combine(externalMod, "init.lua"), "");
    var external = GameInspector.Inspect(separate);
    Require(external.SourceKind == SourceKind.ExternalCetMods && !external.IsValidGame,
        "external CET mod source is NOT proof of effective MO2 game or profiler installation");
    Require(external.CetModCount == 1 && !external.HasVerifiedPhysicalSource,
        "external mod folder is inspectable but not deployable without proven effective source");

    var cetBindings = Path.Combine(root, "bin", "x64", "plugins", "cyber_engine_tweaks", "bindings.json");
    Require(!CaptureKeyInspector.InspectCet(root, true).Confirmed, "missing CET binding is pending, never falsely green");
    File.WriteAllText(cetBindings, "{\"CETProfilerControls\":{\"CETProfiler_Toggle\":34339947158700032}}");
    Require(CaptureKeyInspector.InspectCet(root, true).Confirmed, "CET F11 numeric binding recognized");
    Require(CaptureKeyInspector.ReadCetBinding(root).Value == "F11",
        "read-only CET binding inspection works without asserting installed profiler");
    // Real source may contain case-distinct mod IDs; PowerShell ConvertFrom-Json
    // rejects these, but JsonDocument must preserve both and still find CET F11.
    File.WriteAllText(cetBindings,
        """{"HideMeshes":{},"hideMeshes":{},"CETProfilerControls":{"CETProfiler_Toggle":34339947158700032}}""");
    Require(CaptureKeyInspector.ReadCetBinding(root).Confirmed,
        "case-distinct user mod bindings do not break GUI F11 detection");
    File.WriteAllText(cetBindings, "{\"CETProfilerControls\":{\"CETProfiler_Toggle\":34058472181989376}}");
    Require(CaptureKeyInspector.ReadCetBinding(root).Value == "F10" &&
        !CaptureKeyInspector.ReadCetBinding(root).Confirmed,
        "CET F10 is displayed as detected key and not as synchronized F11");
    File.WriteAllText(cetBindings, "{\"CETProfilerControls\":{\"CETProfiler_Toggle\":123}}");
    var custom = CaptureKeyInspector.InspectCet(root, true);
    Require(custom.Value == "CUSTOM" && !custom.Confirmed, "existing custom CET key is preserved, not claimed synchronized");
    File.WriteAllText(cetBindings, "{malformed");
    Require(!CaptureKeyInspector.InspectCet(root, true).Confirmed, "corrupt CET binding never claims F11");
    Require(!CaptureKeyInspector.InspectCet(root, false).Confirmed, "absent CET backend never claims synchronization");

    var cap = Path.Combine(root, "CapFrameX");
    Directory.CreateDirectory(cap);
    var capExe = Path.Combine(cap, "CapFrameX.exe");
    File.WriteAllText(capExe, "");
    File.WriteAllText(Path.Combine(cap, "portable.json"), "{\"paths\":{\"config\":\"Portable/Configuration\"}}");
    var capSettingsDir = Path.Combine(cap, "Portable", "Configuration");
    Directory.CreateDirectory(capSettingsDir);
    File.WriteAllText(Path.Combine(capSettingsDir, "AppSettings.json"), "{\"CaptureHotKey\":\"F11\"}");
    Require(CaptureKeyInspector.InspectCapFrameX(capExe).Confirmed, "CapFrameX portable F11 checked read-only");
    File.WriteAllText(Path.Combine(capSettingsDir, "AppSettings.json"), "{\"CaptureHotKey\":\"F9\"}");
    Require(!CaptureKeyInspector.InspectCapFrameX(capExe).Confirmed, "CapFrameX conflicting key must not be overwritten");
    Require(!CaptureKeyInspector.InspectCapFrameX(null).Confirmed, "optional missing CapFrameX not falsely green");


    Require(ComponentCommandParser.Parse(BackendKind.Cet, "collect", 0,
            "{\"ok\":true,\"destination\":\"C:/capture\"}", "").ArchivePath == "C:/capture",
        "CET collect reads its own destination field");
    Require(ComponentCommandParser.Parse(BackendKind.Grsp, "collect", 0,
            "{\"ok\":true,\"result\":{\"path\":\"C:/red\"}}", "").ArchivePath == "C:/red",
        "GRSP collect reads wrapped path");
    Require(!ComponentCommandParser.Parse(BackendKind.Grsp, "collect", 0,
            "{\"ok\":true,\"result\":{}}", "").Ok,
        "missing GRSP archive cannot unlock the next page");
    Require(!ComponentCommandParser.Parse(BackendKind.Cet, "collect", 0,
            "{\"ok\":true}", "").Ok,
        "missing CET archive cannot unlock the next page");
    Require(!ComponentCommandParser.Parse(BackendKind.Cet, "install", 1,
            "", "{\"ok\":false,\"error\":\"foreign profiler already installed\"}").Ok,
        "native owner installation failures propagate");
    Require(!ComponentCommandParser.Parse(BackendKind.Cet, "restore", 0,
            "invalid", "").Ok,
        "malformed restore reply is not accepted as recovery");
    Require(!ComponentCommandParser.Parse(BackendKind.Grsp, "restore", 0,
            "{\"ok\":true}", "").Ok,
        "missing GRSP result wrapper cannot claim restore complete");
    Require(!ComponentBundleVerifier.Inspect(root).Ready,
        "install is blocked when no CI component provenance manifest is staged");

    var bundleDir = Path.Combine(root, "staged");
    var cetBundleExe = BackendLocator.Executable(bundleDir, BackendKind.Cet);
    var redBundleExe = BackendLocator.Executable(bundleDir, BackendKind.Grsp);
    Directory.CreateDirectory(Path.GetDirectoryName(cetBundleExe)!);
    Directory.CreateDirectory(Path.GetDirectoryName(redBundleExe)!);
    File.WriteAllText(cetBundleExe, "CET fixture");
    File.WriteAllText(redBundleExe, "GRSP fixture");
    static string Hash(string file) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
    var items = new[]
    {
        new { id = "cet", executable = "components/cet/G-CET-Runtime-Profiler.exe",
            sha256 = Hash(cetBundleExe), sourceCommit = new string('a', 40), ciRun = 1, artifactId = 1,
            releaseSha256 = new string('a', 64) },
        new { id = "grsp", executable = "components/grsp/G-REDscript-Profiler.exe",
            sha256 = Hash(redBundleExe), sourceCommit = new string('b', 40), ciRun = 0, artifactId = 0,
            releaseSha256 = new string('b', 64) }
    };
    var payloadPaths = new[]
    {
        "components/cet/payload/cyber_engine_tweaks.PROFILER.dll",
        "components/cet/payload/0-Engine/modules/G-CET/Scheduler.lua",
        "components/cet/payload/CETProfilerControls/init.lua",
        "components/grsp/payload/G-REDscript-Profiler.dll",
        "components/presentmon/PresentMon.exe"
    };
    var payloads = payloadPaths.Select(path =>
    {
        var full = Path.Combine(bundleDir, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "payload fixture: " + path);
        return new { path, sha256 = Hash(full) };
    }).ToArray();
    var manifestPath = Path.Combine(bundleDir, "components", "manifest.json");
    File.WriteAllText(manifestPath, System.Text.Json.JsonSerializer.Serialize(
        new { schemaVersion = 2, components = items, payloads }));
    Require(ComponentBundleVerifier.Inspect(bundleDir).Ready,
        "complete SHA-matched source/CI-staged component manifest passes read-only identity gate");
    var goodStatus = LiveProfilerStateParser.Parse(
        """{"ok":true,"cet":"OFFICIAL","managed":false,"captureReadyForCollection":false}""",
        """{"ok":true,"result":{"State":"NOT_INSTALLED","ManagedStatePresent":false,"CompletedCaptureCount":0,"LegacyDllPresent":false}}""");
    Require(goodStatus.CleanForInstall && !goodStatus.BothInstalled,
        "CET/GRSP real owner JSON fields establish clean preflight without guessing");
    var installedStatus = LiveProfilerStateParser.Parse(
        """{"ok":true,"cet":"PROFILER_ACTIVE","managed":true,"captureReadyForCollection":true}""",
        """{"ok":true,"result":{"State":"INSTALLED_CURRENT","ManagedStatePresent":true,"CompletedCaptureCount":1,"LegacyDllPresent":false}}""");
    Require(installedStatus.BothInstalled && installedStatus.BothCaptured,
        "both owner-reported installed payloads and captured state verified before collection");
    var installedNoCapture = installedStatus with
    {
        CetCaptureReady = false, GrspCaptureReady = false
    };
    Require(installedNoCapture.BothInstalled &&
        installedNoCapture.CanLaunch(hasCurrentSession: true, gameRunning: false) &&
        !installedNoCapture.CanCollect(hasCurrentSession: true, gameRunning: false),
        "installing both profilers enables launch but NEVER enables Collect before F11 completion");
    Require(!installedNoCapture.CanLaunch(hasCurrentSession: false, gameRunning: false) &&
        !installedNoCapture.CanLaunch(hasCurrentSession: true, gameRunning: true),
        "reopened app cannot launch without ownership journal or while Cyberpunk is still running");
    Require(installedStatus.CanCollect(hasCurrentSession: true, gameRunning: false) &&
        !installedStatus.CanCollect(hasCurrentSession: true, gameRunning: true) &&
        !installedStatus.CanCollect(hasCurrentSession: false, gameRunning: false) &&
        !installedStatus.CanLaunch(hasCurrentSession: true, gameRunning: false),
        "only completed dual-domain owner capture and closed game unlock Collect, not another launch");
    Require(!(installedStatus with { CetCaptureReady = false })
            .CanCollect(hasCurrentSession: true, gameRunning: false) &&
        !(installedStatus with { GrspCaptureReady = false })
            .CanCollect(hasCurrentSession: true, gameRunning: false),
        "both source-owner F11 captures are required for collection");

    // Strict original framework versions are not rechecked while GCO's
    // temporary native profiler is installed and both owners verify identity.
    var sessionPackage = Path.Combine(root, "FrameworkSessionPackage");
    var sessionResults = Path.Combine(sessionPackage, "RESULTS");
    Directory.CreateDirectory(sessionResults);
    var sessionJournal = Path.Combine(sessionResults, "GCO-active-profile-session.json");
    var sessionGame = Path.Combine(root, "FrameworkSessionGame");
    Directory.CreateDirectory(sessionGame);
    var sessionWorkflow = new UnifiedProfilerWorkflow(sessionPackage);
    void SessionStage(string stage, string path, string id = "0123456789abcdef0123456789abcdef")
        => File.WriteAllText(sessionJournal, System.Text.Json.JsonSerializer.Serialize(
            new { gameRoot = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar), stage, sessionId = id }));
    Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedNoCapture) &&
            !sessionWorkflow.HasSessionForGame(sessionGame) &&
            sessionWorkflow.ReadRecoveryGameRoot() is null &&
            sessionWorkflow.ReadRecoverySessionId(sessionGame) is null,
        "absent ownership journal shows INSTALL, never RESTORE or path lock");
    foreach (var stage in new[] { "install-started", "cet-installed", "owners-installed" })
    {
        SessionStage(stage, sessionGame);
        Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedNoCapture) &&
                sessionWorkflow.HasSessionForGame(sessionGame) &&
                sessionWorkflow.ReadRecoveryGameRoot() == Path.GetFullPath(sessionGame) &&
                sessionWorkflow.ReadRecoverySessionId(sessionGame) == "0123456789abcdef0123456789abcdef",
            "partial install reopens on its stored root and exposes RESTORE without any capture index: " + stage);
    }
    SessionStage("both-installed", sessionGame);
    Require(sessionWorkflow.HasSessionForGame(sessionGame) &&
            !sessionWorkflow.HasSessionForGame(Path.Combine(root, "AnotherCyberpunk")) &&
            sessionWorkflow.ReadRecoverySessionId(Path.Combine(root, "AnotherCyberpunk")) is null &&
            sessionWorkflow.ReadRecoveryGameRoot() == Path.GetFullPath(sessionGame) &&
            sessionWorkflow.HasRecoveryJournal,
        "a pending journal locks its original game path and disallows restoring a different game");
    Require(sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedNoCapture) &&
            sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedStatus),
        "owner-verified install freezes framework admission after CET native replacement");
    Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, goodStatus) &&
            !sessionWorkflow.HasInstalledFrameworkBaseline(Path.Combine(root, "WrongGame"), installedStatus),
        "unmanaged or mismatched game install never inherits the pinned baseline");
    SessionStage("capture-attempt", sessionGame);
    Require(sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedNoCapture),
        "restarted capture retains game-bound framework admission");
    SessionStage("capture-attempt", sessionGame, "");
    Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedStatus) &&
            sessionWorkflow.ReadRecoverySessionId(sessionGame) is null &&
            sessionWorkflow.ReadRecoveryGameRoot() == Path.GetFullPath(sessionGame),
        "invalid session identity does not authorize profiling but retains original recovery path");
    File.WriteAllText(sessionJournal, "{broken-json");
    Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedStatus) &&
            !sessionWorkflow.HasSessionForGame(sessionGame) &&
            sessionWorkflow.ReadRecoveryGameRoot() is null &&
            sessionWorkflow.ReadRecoverySessionId(sessionGame) is null &&
            sessionWorkflow.HasRecoveryJournal,
        "corrupt journal retains RESTORE availability without guessing a file-restoration target");
    File.Delete(sessionJournal);
    Require(!sessionWorkflow.HasInstalledFrameworkBaseline(sessionGame, installedStatus) &&
            !sessionWorkflow.HasSessionForGame(sessionGame) &&
            sessionWorkflow.ReadRecoveryGameRoot() is null &&
            sessionWorkflow.ReadRecoverySessionId(sessionGame) is null &&
            !sessionWorkflow.HasRecoveryJournal,
        "owner-verified restore removes journal, unlocks Game Root and re-enables strict INSTALL preflight");

    // Source-owner restore remains accessible when the GCO journal is missing
    // or corrupt. A marker is a trigger only: CET/GRSP decide actual deletion.
    Require(!sessionWorkflow.HasOwnerRestoreState(sessionGame) &&
            !sessionWorkflow.RestoreActionAvailable(sessionGame),
        "no journal and no owner markers leaves RESTORE unavailable");
    var cetMarker = Path.Combine(sessionGame, "bin", "x64", "plugins",
        ".cet_runtime_profiler");
    Directory.CreateDirectory(cetMarker);
    Require(sessionWorkflow.HasOwnerRestoreState(sessionGame) &&
            sessionWorkflow.RestoreActionAvailable(sessionGame) &&
            !sessionWorkflow.HasSessionForGame(sessionGame),
        "missing GCO journal cannot hide CET-owned restoration");
    Directory.Delete(cetMarker, recursive: true);
    var grspMarker = Path.Combine(sessionGame, "red4ext", "plugins",
        "G-REDscript-Profiler", ".manager_state.json");
    Directory.CreateDirectory(Path.GetDirectoryName(grspMarker)!);
    File.WriteAllText(grspMarker, "{damaged-owner-json");
    Require(sessionWorkflow.HasOwnerRestoreState(sessionGame) &&
            sessionWorkflow.RestoreActionAvailable(sessionGame),
        "damaged GRSP owner JSON still supplies an authoritative restore marker");
    File.WriteAllText(sessionJournal, "{damaged-gco-json");
    Require(sessionWorkflow.ReadRecoveryGameRoot() is null &&
            sessionWorkflow.RestoreActionAvailable(sessionGame) &&
            !sessionWorkflow.HasSessionForGame(sessionGame),
        "corrupt GCO journal does not suppress source-owner RESTORE");
    File.Delete(sessionJournal);
    File.Delete(grspMarker);
    Require(!sessionWorkflow.RestoreActionAvailable(sessionGame),
        "RESTORE action returns to INSTALL when neither owner remains");

    // Archive copies are verified, immutable evidence for Continue.
    var archiveGame = Path.Combine(root, "CaptureGame");
    Directory.CreateDirectory(archiveGame);
    var archiveRoot = Path.Combine(root, "OriginalArchives");
    var cetSource = Path.Combine(archiveRoot, "CET");
    var redSource = Path.Combine(archiveRoot, "RED");
    Directory.CreateDirectory(cetSource);
    Directory.CreateDirectory(redSource);
    File.WriteAllText(Path.Combine(cetSource, "CET_Summary.json"), "{\"capture\":\"CET\"}");
    File.WriteAllText(Path.Combine(redSource, "GRSP_Summary.json"), "{\"capture\":\"RED\"}");
    // Mirror the real source-owner wire contracts, not invented generic
    // STOP fields: CET F11 emits CAPTURE_START + PAUSE; GRSP uses STOP_REQUEST.
    // Source-locked fixtures preserve the CI runner's local-time equivalent.
    var sampleLocal = new DateTime(2026, 11, 5, 22, 40, 0, DateTimeKind.Local);
    var sampleUnix = new DateTimeOffset(sampleLocal).ToUnixTimeMilliseconds();
    Directory.CreateDirectory(Path.Combine(cetSource, "Data", "Runtime"));
    Directory.CreateDirectory(Path.Combine(redSource, "Data", "Runtime"));
    File.WriteAllText(Path.Combine(cetSource, "Data", "Runtime", "CET_Runtime_Profile_Markers.csv"),
        "Sequence,CaptureMs,UnixEpochMs,Label,DroppedMarkersAtDump\n" +
        "1,0.000000," + (sampleUnix + 100) + ",CAPTURE_START,0\n" +
        "2,800.000000," + (sampleUnix + 900) + ",PAUSE,0\n");
    // GRSP and PresentMon both use Windows QueryPerformanceCounter.
    // 10,000 QPC ticks/ms is a synthetic fixture rate, not a runtime constant.
    var qpcOrigin = 1_141_273_085_012L;
    const long fixtureTicksPerMs = 10_000;
    File.WriteAllText(Path.Combine(redSource, "Data", "Runtime", "GRSP_Markers.csv"),
        "capture_id,scenario,event,qpc,capture_ms,unix_ms\n" +
        "1,test,START," + (qpcOrigin + 110 * fixtureTicksPerMs) +
            ",0.000," + (sampleUnix + 110) + "\n" +
        "1,test,STOP_REQUEST," + (qpcOrigin + 850 * fixtureTicksPerMs) +
            ",740.000," + (sampleUnix + 850) + "\n");
    var package = Path.Combine(root, "GCO-package");
    var sessionId = Guid.NewGuid().ToString("N");
    var emptyCapture = CollectedCaptureStore.Read(package, archiveGame, sessionId);
    Require(!emptyCapture.HasAny, "no old files treated as a new session");
    var cetCopy = CollectedCaptureStore.CopyOwner(package, archiveGame, sessionId,
        BackendKind.Cet, cetSource);
    Require(cetCopy.HasAny && cetCopy.Cet is not null && cetCopy.Redscript is null &&
        File.Exists(Path.Combine(CollectedCaptureStore.DomainFolder(package, sessionId, "CET"),
            "CET_Summary.json")), "CET-only capture copied under GCO root RESULTS");
    Require(CaptureCollectionNotice.MissingCaptures(emptyCapture) ==
        "Missing captures: CET, REDscript, PresentMon",
        "collection popup lists only missing domains when there is no evidence");
    Require(CaptureCollectionNotice.MissingCaptures(cetCopy) ==
        "Missing captures: REDscript, PresentMon",
        "collection popup omits captured CET and shows only missing REDscript and PresentMon");
    var redCopy = CollectedCaptureStore.CopyOwner(package, archiveGame, sessionId,
        BackendKind.Grsp, redSource);
    Require(redCopy.Cet is not null && redCopy.Redscript is not null,
        "second capture merges into one session without losing CET");
    Require(CaptureCollectionNotice.MissingCaptures(redCopy) ==
        "Missing capture: PresentMon",
        "CET and REDscript collected: popup says only missing PresentMon");
    Require(CaptureCollectionNotice.MissingCaptures(
        redCopy with { FrameTimeCsv = "PresentMon.csv" }) is null,
        "no popup when all three captures were collected");
    Require(CaptureCollectionNotice.MissingCaptures(
        redCopy with { Cet = null, FrameTimeCsv = "PresentMon.csv" }) ==
        "Missing capture: CET",
        "collection notice names only missing CET when others are present");

    // A small explicit catalog supplies human-readable console diagnostics;
    // only the verified official 0.5.31 executable+library is admissible.
    var knownRedscriptExecutables = new (string Hash, string Version)[]
    {
        ("CE40C4663E3E20DDD0BF8173DEC993699C597832D09F87636EDAADEAEB6D344B", "0.5.28"),
        ("8FE63C150ABCDD04E67419F3B144CC0652761C3B636D2978438721609ABB93F7", "0.5.30"),
        (RedscriptCompilerFingerprints.Official031Exe, "0.5.31"),
        ("F7BF0A5A0986AEC61D360AE79A3E957B8E21C0781309193A2A056C7BDE0E90BC", "0.5.32")
    };
    foreach (var (hash, version) in knownRedscriptExecutables)
        Require(RedscriptCompilerFingerprints.IdentifyExecutable(hash) == version &&
            RedscriptCompilerFingerprints.IdentifyExecutable(hash.ToLowerInvariant()) == version,
            "known redscript " + version + " compiler SHA-256 is recognized case-independently");
    Require(RedscriptCompilerFingerprints.IdentifyExecutable(
            "00" + RedscriptCompilerFingerprints.Official031Exe[2..]) is null &&
        RedscriptCompilerFingerprints.IdentifyExecutable(null) is null,
        "unknown or modified compiler hash is not guessed into a supported version");

    // redscript 0.5.31 is an engine/tools compiler, not a RED4ext plugin.
    var fakeRedscript = Path.Combine(root, "RedscriptDetectionFixture");
    var redscriptTools = Path.Combine(fakeRedscript, "engine", "tools");
    var redscriptConfig = Path.Combine(fakeRedscript, "engine", "config", "base");
    var wrongOldLocation = Path.Combine(fakeRedscript, "red4ext", "plugins", "redscript");
    Directory.CreateDirectory(wrongOldLocation);
    File.WriteAllText(Path.Combine(wrongOldLocation, "redscript.dll"), "not a real compiler");
    Require(!FrameworkPreflight.InspectRedscript(fakeRedscript).Present,
        "obsolete RED4ext plugin path never qualifies as redscript");
    Directory.CreateDirectory(redscriptTools);
    File.WriteAllText(Path.Combine(redscriptTools, "scc.dll"), "alternate name stub");
    Require(FrameworkPreflight.InspectRedscript(fakeRedscript) is
        { Present: true, StructureCompatible: false },
        "engine/tools/scc.dll is recognized as partial evidence, never a complete official compiler");
    File.Delete(Path.Combine(redscriptTools, "scc.dll"));
    File.WriteAllText(Path.Combine(redscriptTools, "scc.exe"), "test compiler stub");
    var incompleteCompiler = FrameworkPreflight.InspectRedscript(fakeRedscript);
    Require(incompleteCompiler.Present && !incompleteCompiler.StructureCompatible,
        "partial engine/tools redscript install is recognized but safely refused");
    File.WriteAllText(Path.Combine(redscriptTools, "scc_lib.dll"), "test library stub");
    Directory.CreateDirectory(redscriptConfig);
    File.WriteAllText(Path.Combine(redscriptConfig, "scripts.ini"), "[Scripts]\\nEnableCompilation=true");
    var installedCompiler = FrameworkPreflight.InspectRedscript(fakeRedscript);
    Require(installedCompiler.Present && installedCompiler.StructureCompatible &&
        FrameworkPreflight.Evaluate(new(
            new(true, "2.31"), new(true, "1.37.1"), new(true, "0.18.6"),
            new(true, "1.30.0"), installedCompiler)).Issues
            .All(issue => issue != "redscript 0.5.31 is missing"),
        "engine/tools scc compiler and scripts.ini are detected independent of RED4ext");
    Require(installedCompiler.Version is null &&
        FrameworkPreflight.Evaluate(new(
            new(true, "2.31"), new(true, "1.37.1"), new(true, "0.18.6"),
            new(true, "1.30.0"), installedCompiler)).Issues
            .Contains("redscript compatibility could not be verified"),
        "unknown binary version cannot be guessed from mere file presence");
    File.Delete(Path.Combine(redscriptTools, "scc_lib.dll"));
    Require(FrameworkPreflight.InspectRedscript(fakeRedscript) is
        { Present: true, StructureCompatible: false },
        "missing shared compiler library reports incomplete installation");

    // CI supplies an unpacked, SHA-256-verified upstream v0.5.31 Windows
    // release as a physical fixture. This tests actual official binary
    // acceptance, not just synthetic versions passed to Evaluate().
    var officialRedscriptRoot = Environment.GetEnvironmentVariable(
        "GCO_REDSCRIPT_REFERENCE_GAME_ROOT");
    if (!string.IsNullOrWhiteSpace(officialRedscriptRoot))
    {
        var official = FrameworkPreflight.InspectRedscript(officialRedscriptRoot);
        Require(official is { Present: true, Version: "0.5.31", StructureCompatible: true },
            "official redscript 0.5.31 compiler pair is physically identified");
        var officialStack = new GameFrameworkEvidence(
            new(true, "2.31"), new(true, "1.37.1"), new(true, "0.18.0"),
            new(true, "1.30.0"), official);
        Require(FrameworkPreflight.Evaluate(officialStack).Ready,
            "official redscript 0.5.31 binaries permit full compatible GCO preflight");

        var liveExe = Path.Combine(redscriptTools, "scc.exe");
        var liveLibrary = Path.Combine(redscriptTools, "scc_lib.dll");
        File.Copy(Path.Combine(officialRedscriptRoot, "engine", "tools", "scc.exe"),
            liveExe, overwrite: true);
        File.Copy(Path.Combine(officialRedscriptRoot, "engine", "tools", "scc_lib.dll"),
            liveLibrary, overwrite: true);
        Require(FrameworkPreflight.InspectRedscript(fakeRedscript).Version == "0.5.31",
            "genuine compiler files pass physical redscript detection in target layout");

        using (var modified = new FileStream(liveExe, FileMode.Append, FileAccess.Write))
            modified.WriteByte(0x5A);
        var wrongExe = FrameworkPreflight.InspectRedscript(fakeRedscript);
        Require(wrongExe is { Present: true, Version: null, StructureCompatible: true } &&
            !FrameworkPreflight.Evaluate(officialStack with { Redscript = wrongExe }).Ready,
            "changed/other-version scc.exe is refused even when the library is valid");

        File.Copy(Path.Combine(officialRedscriptRoot, "engine", "tools", "scc.exe"),
            liveExe, overwrite: true);
        using (var modified = new FileStream(liveLibrary, FileMode.Append, FileAccess.Write))
            modified.WriteByte(0x5A);
        var wrongLibrary = FrameworkPreflight.InspectRedscript(fakeRedscript);
        var mismatchPreflight = FrameworkPreflight.Evaluate(
            officialStack with { Redscript = wrongLibrary });
        Require(wrongLibrary is { Present: true, Version: null, StructureCompatible: true } &&
            !mismatchPreflight.Ready &&
            mismatchPreflight.Detail.Contains("scc_lib.dll does not match the official 0.5.31"),
            "a mismatched companion DLL is blocked with an actionable console diagnostic");
        foreach (var unsupported in new[] { "0.5.28", "0.5.30", "0.5.32" })
        {
            var unsupportedPreflight = FrameworkPreflight.Evaluate(officialStack with
            {
                Redscript = new FrameworkEvidence(true, unsupported)
            });
            Require(!unsupportedPreflight.Ready &&
                unsupportedPreflight.Detail.Contains(
                    "redscript requires 0.5.31; found " + unsupported),
                "recognized redscript " + unsupported + " reports its version without unlocking install");
        }
    }

    // Version acceptance: exact 2.31/CET/RED4ext/redscript; 0-Engine presence-only.
    static FrameworkEvidence E(string? v, bool exists = true, bool shape = true) =>
        new(exists, v, shape);
    GameFrameworkEvidence Full(string? engine = null) =>
        new(E("2.3.1"), E("1.37.1"), E(engine), E("1.30.0"), E("0.5.31"));
    Require(FrameworkPreflight.Evaluate(Full()).Ready,
        "0-Engine with no identifiable version passes presence-only admission");
    foreach (var oldOrNew in new[] { "0.1.0", "0.17.2", "0.18.0", "0.18.6", "0.19.0", "999.0.0" })
        Require(FrameworkPreflight.Evaluate(Full(oldOrNew)).Ready,
            "0-Engine " + oldOrNew + " does not gate profiler installation");
    Require(FrameworkPreflight.Evaluate(Full() with
        { ZeroEngine = E(null, shape: false) }).Ready,
        "0-Engine unknown source shape does not block profiler installation");
    Require(!FrameworkPreflight.Evaluate(Full() with
        { ZeroEngine = E(null, exists: false) }).Ready &&
        FrameworkPreflight.Evaluate(Full() with
        { ZeroEngine = E(null, exists: false) }).Detail.Contains("0-Engine/init.lua"),
        "absent 0-Engine folder/init.lua blocks with an actionable path");

    // Physical installation fixture: require the CET mods/0-Engine directory
    // and init.lua, but never parse versions, modules or scheduler internals.
    var zeroGame = Path.Combine(root, "ZeroEnginePresenceFixture");
    var zeroMods = Path.Combine(zeroGame, "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods");
    var zeroDir = Path.Combine(zeroMods, "0-Engine");
    Directory.CreateDirectory(zeroMods);
    Require(FrameworkPreflight.Inspect(zeroGame).Issues.Any(i =>
        i.Contains("0-Engine/init.lua")),
        "CET mods directory without 0-Engine fails preflight");
    Directory.CreateDirectory(zeroDir);
    Require(FrameworkPreflight.Inspect(zeroGame).Issues.Any(i =>
        i.Contains("0-Engine/init.lua")),
        "empty 0-Engine directory lacking init.lua fails preflight");
    File.WriteAllText(Path.Combine(zeroDir, "init.lua"),
        "-- old/custom 0-Engine; deliberately no identifiable version or modules");
    Require(!FrameworkPreflight.Inspect(zeroGame).Issues.Any(i =>
        i.Contains("0-Engine")),
        "0-Engine directory plus init.lua passes without version/module inspection");
    File.Delete(Path.Combine(zeroDir, "init.lua"));
    Require(FrameworkPreflight.Inspect(zeroGame).Issues.Any(i =>
        i.Contains("0-Engine/init.lua")),
        "removing 0-Engine init.lua revokes GCO preflight admission");

    var badFrameworks = FrameworkPreflight.Evaluate(new(
        E("2.5"), E("1.38.0"), E(null, false), E("1.31.0"), E("0.5.32")));
    Require(!badFrameworks.Ready && badFrameworks.Issues.Count == 5 &&
        badFrameworks.Detail.Contains("0-Engine/init.lua") &&
        badFrameworks.Detail.Contains("CET requires 1.37.1; found 1.38.0"),
        "all incompatible fixed frameworks and missing 0-Engine are reported");
    Require(badFrameworks.Gates.Count == 4 &&
        badFrameworks.Gates[0] is { Name: "CET", Ready: false, Present: true, Found: "1.38.0" } &&
        badFrameworks.Gates[1] is { Name: "0-Engine", Ready: false, Present: false } &&
        badFrameworks.Gates[2] is { Name: "RED4ext", Ready: false, Found: "1.31.0" } &&
        badFrameworks.Gates[3] is { Name: "redscript", Ready: false, Found: "0.5.32" },
        "all four framework indicators independently expose the authoritative mismatches");
    var gameOnlyWrong = FrameworkPreflight.Evaluate(Full() with { Game = E("2.5") });
    Require(!gameOnlyWrong.Ready && gameOnlyWrong.Gates.Count == 4 &&
        gameOnlyWrong.Gates.All(gate => gate.Ready) &&
        FrameworkPreflightResult.FromVerifiedInstalledBaseline().Gates.All(gate => gate.Ready),
        "game version failure never turns valid individual framework checks red; pinned journal is verified");
    var singleBad = FrameworkPreflight.Evaluate(Full() with { Cet = E("1.38.1") });
    Require(!singleBad.Ready && !singleBad.Gates[0].Ready &&
        singleBad.Gates.Skip(1).All(gate => gate.Ready),
        "one incompatible framework turns only its own icon red while install remains blocked");
    var unknownCompiler = FrameworkPreflight.Evaluate(Full() with { Redscript = E(null) });
    Require(!unknownCompiler.Gates[3].Ready && unknownCompiler.Gates[3].Present &&
        unknownCompiler.Gates.Take(3).All(gate => gate.Ready),
        "unverifiable redscript shows its own failure without inventing a version");
    Require(!FrameworkPreflight.Evaluate(Full() with
        { Redscript = E(null) }).Ready,
        "an existing but unverifiable compiler is not declared compatible");
    Require(!CaptureAdmissionPolicy.CanCollect(true, true, installedNoCapture) &&
        !CaptureAdmissionPolicy.CanCollect(true, true, installedNoCapture, emptyCapture) &&
        !CaptureAdmissionPolicy.CanCollect(true, true,
            installedStatus with { CetCaptureReady = false }) &&
        !CaptureAdmissionPolicy.CanCollect(true, true,
            installedStatus with { GrspCaptureReady = false }) &&
        CaptureAdmissionPolicy.CanCollect(true, true, installedStatus, emptyCapture) &&
        !CaptureAdmissionPolicy.CanCollect(true, false, installedStatus) &&
        !CaptureAdmissionPolicy.CanCollect(false, true, installedStatus),
        "Collect requires BOTH current native captures; launch/PresentMon alone never qualify");
    Require(!CaptureAdmissionPolicy.CanContinue(emptyCapture, true) &&
        !CaptureAdmissionPolicy.CanContinue(cetCopy, true) &&
        !CaptureAdmissionPolicy.CanContinue(redCopy, true),
        "Continue remains blocked until explicit Collect has recorded two captures");
    var attemptedDual = CollectedCaptureStore.MarkCollectionAttempted(package, archiveGame, sessionId, presentMonStopped: true);
    Require(CaptureAdmissionPolicy.CanContinue(attemptedDual, true) &&
        !CaptureAdmissionPolicy.CanContinue(attemptedDual, false),
        "dual native capture allows Continue without PresentMon only after stopped collection");
    Require(!CaptureAdmissionPolicy.CanCollect(true, true, installedStatus, attemptedDual) &&
        !CaptureAdmissionPolicy.CanCollect(true, true, installedStatus,
            attemptedDual with { Cet = null, Redscript = null,
                FrameTimeCsv = null, FrameTimeEvidence = null }),
        "sealed Collect is one-shot even if later results disappear");
    var newAttempt = CollectedCaptureStore.Read(package, archiveGame, Guid.NewGuid().ToString("N"));
    Require(CaptureAdmissionPolicy.CanCollect(true, true, installedStatus, newAttempt) &&
        !newAttempt.CollectInvoked,
        "new capture identity permits Collect only after fresh dual-native readiness");
    var bothMissing = CaptureAdmissionPolicy.PendingCaptureGuidance((false, false));
    var cetOnly = CaptureAdmissionPolicy.PendingCaptureGuidance((true, false));
    var redOnly = CaptureAdmissionPolicy.PendingCaptureGuidance((false, true));
    var bothReady = CaptureAdmissionPolicy.PendingCaptureGuidance((true, true));
    Require(!CaptureAdmissionPolicy.CanCollect(true, true, installedNoCapture, newAttempt) &&
        bothMissing == "NO CET gameplay recording | NO REDscript gameplay recording | START again or RESTORE" &&
        cetOnly.Contains("CET gameplay recording available") &&
        cetOnly.Contains("NO REDscript gameplay recording") &&
        redOnly.Contains("NO CET gameplay recording") &&
        redOnly.Contains("REDscript gameplay recording available") &&
        bothReady.Contains("Click COLLECT RESULTS") &&
        new[] { bothMissing, cetOnly, redOnly, bothReady }
            .All(message => message.Length <= UserFacingConsoleText.MaxLength),
        "reopened capture reports factual gameplay recording availability in concise console copy");
    var oneShotId = Guid.NewGuid().ToString("N");
    var oneShotIndex = CollectedCaptureStore.Read(package, archiveGame, oneShotId);
    var oneShot = CollectedCaptureStore.MarkCollectInvoked(
        package, archiveGame, oneShotId);
    Require(oneShot.CollectInvoked && !oneShot.CollectionAttempted &&
        CollectedCaptureStore.Read(package, archiveGame, oneShotId).CollectInvoked &&
        CaptureAdmissionPolicy.CanCollect(true, true, installedStatus, oneShot) &&
        CaptureAdmissionPolicy.CanCollect(true, true, installedStatus,
            CollectedCaptureStore.Read(package, archiveGame, oneShotId)),
        "failed Collect click retains retry admission across GUI restart");
    Require(CaptureAdmissionPolicy.AvailableNativeCaptures(installedNoCapture,
            attemptedDual with { CollectionAttempted = false, CollectInvoked = false }).Cet &&
        CaptureAdmissionPolicy.AvailableNativeCaptures(installedNoCapture,
            attemptedDual with { CollectionAttempted = false, CollectInvoked = false }).Redscript &&
        CaptureAdmissionPolicy.CanCollect(true, true, installedNoCapture,
            attemptedDual with { CollectionAttempted = false, CollectInvoked = false }),
        "hash-indexed CET+GRSP copies may qualify an interrupted collection without live data");
    Require(CaptureAdmissionPolicy.CanCollect(true, true, goodStatus,
            attemptedDual with { CollectionAttempted = false, CollectInvoked = false }) &&
        !CaptureAdmissionPolicy.CanCollect(true, true, goodStatus, emptyCapture),
        "restored installation admits only preserved dual-native evidence");
    Require(!CaptureAdmissionPolicy.AvailableNativeCaptures(installedNoCapture,
            emptyCapture).Cet &&
        !CaptureAdmissionPolicy.AvailableNativeCaptures(installedStatus,
            emptyCapture with { CetReadyBeforeAttempt = true }).Cet &&
        !CaptureAdmissionPolicy.AvailableNativeCaptures(installedStatus,
            emptyCapture with { RedscriptReadyBeforeAttempt = true }).Redscript,
        "missing or stale native captures never acquire readiness from a previous launch");
    var fullCaptureStatus = CaptureAdmissionPolicy.CollectionStatus(attemptedDual);
    var missingRedStatus = CaptureAdmissionPolicy.CollectionStatus(
        attemptedDual with { Redscript = null });
    Require(fullCaptureStatus.Contains("PresentMon MISSING") &&
        fullCaptureStatus.Contains("Continue available") &&
        fullCaptureStatus.Length <= UserFacingConsoleText.MaxLength,
        "completed capture shows concise, accurate domain status without blocking on PresentMon");
    Require(missingRedStatus.Contains("REDscript MISSING") &&
        missingRedStatus.Contains("Continue unavailable") &&
        missingRedStatus.Length <= UserFacingConsoleText.MaxLength,
        "missing GRSP capture shows the actual problem without an oversized console essay");
    var staleStatus = CaptureAdmissionPolicy.CollectionStatus(
        attemptedDual with { Redscript = null, RedscriptReadyBeforeAttempt = true });
    Require(staleStatus.Contains("Old native data excluded") &&
        staleStatus.Length <= UserFacingConsoleText.MaxLength,
        "stale native captures are still explicitly excluded in user-facing copy");
    var longError = "RECOVERY REQUIRED: An owner manager reported an unverified restored file at " +
        @"D:\Games\Cyberpunk 2077\red4ext\plugins\G-REDscript-Profiler.dll" +
        " and could not confirm the original binary after retrying.";
    Require(UserFacingConsoleText.Failure("Recovery required", longError)
            .Contains("files may still be modified") &&
        UserFacingConsoleText.Failure("Recovery required", longError).Length <=
            UserFacingConsoleText.MaxLength,
        "restore errors stay short while warning that original files may still be modified");
    Require(UserFacingConsoleText.Failure("Start", "Cyberpunk2077.exe is missing.")
            .Contains("Cyberpunk2077.exe is missing") &&
        UserFacingConsoleText.Failure("Collection", "Close Cyberpunk before collecting results.")
            == "Close Cyberpunk before continuing.",
        "short actionable errors and the close-game requirement stay visible");
    Require(UserFacingConsoleText.Compact(
        "This is an overlong internal operation diagnostic. " + new string('x', 180))
            .Length <= UserFacingConsoleText.MaxLength,
        "unexpected backend diagnostics cannot overflow the Capture console");
    // The Capture console is the only ordinary step-by-step diagnostic panel.
    // Preserve all preflight blockers and next actions, not just a vague error.
    var frameworkGuide = UserFacingConsoleText.FrameworkGuidance(new(
        new[]
        {
            "Cyberpunk 2077 2.31 is required; found 2.5",
            "CET requires 1.37.1; found 1.38.1",
            "0-Engine is missing from CET mods (expected 0-Engine/init.lua)",
            "RED4ext requires 1.30.0; found 1.31.0",
            "redscript requires 0.5.31; found 0.5.32"
        }));
    Require(!frameworkGuide.Contains('\n') &&
        frameworkGuide.Contains("Cyberpunk 2077 2.31 required; found 2.5") &&
        frameworkGuide.Contains("CET requires 1.37.1; found 1.38.1") &&
        frameworkGuide.Contains("0-Engine: missing init.lua") &&
        frameworkGuide.Contains("RED4ext requires 1.30.0; found 1.31.0") &&
        frameworkGuide.Contains("redscript requires 0.5.31; found 0.5.32") &&
        frameworkGuide.Length > UserFacingConsoleText.MaxLength &&
        UserFacingConsoleText.Render(frameworkGuide) == frameworkGuide,
        "every framework blocker flows across the available console width without truncation or hard line breaks");
    Require(UserFacingConsoleText.FrameworkGuidance(new(Array.Empty<string>()))
            == "Frameworks verified. Click INSTALL PROFILERS." &&
        UserFacingConsoleText.FrameworkGuidance(new(
            new[] { "redscript 0.5.31 scc.exe recognized, but scc_lib.dll does not match the official 0.5.31 release." }))
            .Contains("Reinstall official 0.5.31 files.") &&
        UserFacingConsoleText.FrameworkGuidance(new(
            new[] { "CET 1.37.1 is missing" })).Contains("Install the required version."),
        "verified preflight allows install; missing or mismatched dependencies give exact fixes");

    // A verified, completed REDscript recording can have insufficient
    // quality for REDscript edits while independent CET work remains real.
    var qualityRoot = Path.Combine(root, "quality-refusal");
    var qualityId = Guid.NewGuid().ToString("N");
    var qualitySession = CollectedCaptureStore.CreateDatedSessionFolder(qualityRoot, qualityId, DateTimeOffset.Now, archiveGame);
    var qualityArchive = Path.Combine(root, "quality-owner");
    foreach (var file in new[] { "Data/Metadata/GRSP_Status.txt", "Data/Metadata/GCO-F11-Complete.flag",
        "Data/Runtime/GRSP_Markers.csv", "Data/Developer/RSP_CallSites.csv",
        "Data/Developer/RSP_CallbackPressure.csv", "Data/Developer/RSP_CallbackTargets.csv", "GRSP_Summary.json" })
    {
        var path = Path.Combine(qualityArchive, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Path.GetFileName(path) switch
        {
            "GRSP_Status.txt" => "State: COMPLETE",
            "GCO-F11-Complete.flag" => "F11_STOP",
            "GRSP_Summary.json" => """{"health":{"frameQuality":"GOOD","shardMergeOk":false}}""",
            "GRSP_Markers.csv" => "event\nSTART\nSTOP_REQUEST",
            _ => "fixture"
        });
    }
    CollectedCaptureStore.CopyOwner(qualityRoot, archiveGame, qualityId, BackendKind.Cet, cetSource);
    CollectedCaptureStore.CopyOwner(qualityRoot, archiveGame, qualityId, BackendKind.Grsp, qualityArchive);
    var reason = GRedscript.Resolver.Program.RedscriptRefusal(qualitySession);
    Require(reason is not null && new CombinedPassAvailability(1, 0, []) { RedscriptUnavailable = reason }.HasNewOptimizations &&
        !new CombinedPassAvailability(0, 0, []) { RedscriptUnavailable = reason }.HasNewOptimizations,
        "scoped REDscript quality refusal cannot veto real CET work or authorize an empty pass");
    File.AppendAllText(Path.Combine(qualitySession, "G-REDscript", "Data", "Runtime", "GRSP_Markers.csv"), "tamper");
    var proofRejected = false;
    try { GRedscript.Resolver.Program.RedscriptRefusal(qualitySession); }
    catch (InvalidDataException) { proofRejected = true; }
    Require(proofRejected, "REDscript quality refusal cannot mask altered indexed evidence");

    var captureGuide = UserFacingConsoleText.CollectionGuidance(
        attemptedDual with { Redscript = null });
    Require(captureGuide.Contains("REDscript MISSING") &&
        captureGuide.Contains("START CYBERPUNK") && captureGuide.Contains("F11 start") &&
        UserFacingConsoleText.CollectionGuidance(attemptedDual).Contains("Click CONTINUE") &&
        UserFacingConsoleText.CollectionGuidance(
            attemptedDual with { PresentMonStopVerified = false }).Contains("START again or RESTORE"),
        "console guides missing native evidence, verified success and unverified PresentMon stop");
    Require(UserFacingConsoleText.Render("First action.\nSecond action.") ==
            "First action.\nSecond action." &&
        UserFacingConsoleText.Render(string.Join("\n", Enumerable.Repeat(new string('x', 150), 9)))
            .Split('\n').Length == UserFacingConsoleText.MaxGuidanceLines &&
        UserFacingConsoleText.Render(string.Join("\n", Enumerable.Repeat(new string('x', 150), 9)))
            .Split('\n').All(line => line.Length <= UserFacingConsoleText.MaxLength) &&
        !UserFacingConsoleText.Failure("Start", new string('x', 300))
            .Contains("Hover", StringComparison.OrdinalIgnoreCase),
        "console preserves bounded multi-row instructions and never relies on hover-only diagnostics");

    var failedStop = CollectedCaptureStore.MarkCollectionAttempted(package,
        archiveGame, sessionId, presentMonStopped: false);
    Require(CaptureAdmissionPolicy.CollectionStatus(failedStop).Contains(
            "Collect ended. START again or RESTORE.") &&
        CaptureAdmissionPolicy.CollectionStatus(failedStop).Length <=
            UserFacingConsoleText.MaxLength,
        "failed PresentMon stop directs a fresh START instead of a second Collect");
    Require(!CaptureAdmissionPolicy.CanContinue(failedStop, presentMonStopped: true) &&
        !CollectedCaptureStore.Read(package, archiveGame, sessionId).PresentMonStopVerified &&
        !CaptureAdmissionPolicy.CanCollect(true, true, installedStatus, failedStop),
        "failed PresentMon stop is a one-shot Collect; Continue stays disabled after app restart");
    _ = CollectedCaptureStore.MarkCollectionAttempted(package,
        archiveGame, sessionId, presentMonStopped: true);

    Require(File.Exists(Path.Combine(cetSource, "CET_Summary.json")),
        "source-owner archive remains untouched after GCO copy");
    File.AppendAllText(Path.Combine(CollectedCaptureStore.DomainFolder(package,sessionId,"CET"),
        "CET_Summary.json"), "tampered");
    var tamperCaught = false;
    try { CollectedCaptureStore.Read(package, archiveGame, sessionId, verifyHashes: true); }
    catch (InvalidDataException) { tamperCaught = true; }
    Require(tamperCaught, "tampered collected evidence fails SHA-256 verification");


    // A manually restored partial capture is NOT equivalent to Continue.
    var incompleteGame = Path.Combine(root, "IncompleteRestoredGame");
    Directory.CreateDirectory(incompleteGame);
    var incompleteId = Guid.NewGuid().ToString("N");
    var partial = CollectedCaptureStore.CopyOwner(package, incompleteGame,
        incompleteId, BackendKind.Cet, cetSource);
    partial = CollectedCaptureStore.MarkCollectionAttempted(package, incompleteGame,
        incompleteId, presentMonStopped: true);
    CollectedCaptureStore.MarkRestored(package, partial,
        skipCet: false, skipRedscript: true, skipFrameTime: true);
    var partialRestorationRefused = false;
    try { CollectedCaptureStore.ReadRestored(package, incompleteGame, incompleteId); }
    catch (InvalidDataException) { partialRestorationRefused = true; }
    Require(partialRestorationRefused,
        "RESTORE PROFILERS never unlocks ANALYZE when GRSP evidence is missing");

    // Continue invokes owner-managed restore and deletes the active journal.
    // Page 2 must continue reading its bound collection index independently.
    var restoredGame = Path.Combine(root, "RestoredSessionGame");
    Directory.CreateDirectory(restoredGame);
    var restoredId = Guid.NewGuid().ToString("N");
    var restoredCopy = CollectedCaptureStore.CopyOwner(package, restoredGame,
        restoredId, BackendKind.Cet, cetSource);
    var notRestoredRejected = false;
    try { CollectedCaptureStore.ReadRestored(package, restoredGame, restoredId); }
    catch (InvalidDataException) { notRestoredRejected = true; }
    Require(notRestoredRejected, "unrestored capture cannot be opened as the completed analysis page");
    var restoredDual = CollectedCaptureStore.CopyOwner(package, restoredGame,
        restoredId, BackendKind.Grsp, redSource);
    restoredDual = CollectedCaptureStore.MarkCollectionAttempted(package, restoredGame, restoredId, presentMonStopped: true);
    CollectedCaptureStore.MarkRestored(package, restoredDual,
        skipCet: false, skipRedscript: false, skipFrameTime: true);
    var postRestore = CollectedCaptureStore.ReadRestored(package, restoredGame, restoredId);
    Require(postRestore.Restored && postRestore.Cet is not null &&
        postRestore.Redscript is not null && postRestore.CollectionAttempted &&
        postRestore.Skipped is not null &&
        !postRestore.Skipped.Contains("REDscript") && postRestore.Skipped.Contains("FrameTime"),
        "Page 2 can read a verified, restored capture after its owner journal is deleted");
    var wrongGameRejected = false;
    try { CollectedCaptureStore.ReadRestored(package, archiveGame, restoredId); }
    catch (InvalidDataException) { wrongGameRejected = true; }
    Require(wrongGameRejected, "a restored capture never binds to another game root");
    File.AppendAllText(Path.Combine(
        CollectedCaptureStore.DomainFolder(package, restoredId, "CET"), "CET_Summary.json"), "tamper");
    var restoredTamperRejected = false;
    try { CollectedCaptureStore.ReadRestored(package, restoredGame, restoredId); }
    catch (InvalidDataException) { restoredTamperRejected = true; }
    Require(restoredTamperRejected, "analytics refresh refuses modified post-Continue evidence");

    var pmRoot = Path.Combine(root, "GCO-pm-package");
    var pmExe = PresentMonLifecyclePolicy.Executable(pmRoot);
    var pmCsv = Path.Combine(pmRoot, "RESULTS", "GCO-Capture-20261105", "PresentMon.csv");
    Require(PresentMonLifecyclePolicy.IsOwnedProcess(pmRoot, pmExe) &&
        PresentMonLifecyclePolicy.ValidateOutputCsv(pmRoot, pmCsv) == Path.GetFullPath(pmCsv),
        "PresentMon restart is scoped to the bundled process and to the current GCO results directory");
    Require(!PresentMonLifecyclePolicy.IsOwnedProcess(pmRoot,
        Path.Combine(root, "OtherTool", "PresentMon.exe")),
        "an unrelated PresentMon process is never silently treated as GCO-owned");
    var pmTraversalRejected = false;
    try
    {
        PresentMonLifecyclePolicy.ValidateOutputCsv(pmRoot,
            Path.Combine(pmRoot, "RESULTS", "..", "mods", "PresentMon.csv"));
    }
    catch (InvalidDataException) { pmTraversalRejected = true; }
    Require(pmTraversalRejected,
        "elevated PresentMon helper rejects path traversal into game/source directories");
    pmTraversalRejected = false;
    try
    {
        PresentMonLifecyclePolicy.ValidateOutputCsv(pmRoot,
            Path.Combine(root, "OtherTool", "PresentMon.csv"));
    }
    catch (InvalidDataException) { pmTraversalRejected = true; }
    Require(pmTraversalRejected,
        "elevated PresentMon helper refuses destinations outside its own RESULTS");
    // PresentMon CLI contracts: no RegisterHotKey; dedicated ETW session
    // terminator flushes on Collect, not on profiler restore.
    var automaticCsv = PresentMonLifecyclePolicy.NewSessionCsv(pmRoot, sessionId);
    Require(PresentMonLifecyclePolicy.ValidateOutputCsv(pmRoot, automaticCsv) == automaticCsv &&
        automaticCsv.Contains(Path.Combine("GCO-Capture-" + sessionId, "FrameTime")),
        "fresh PresentMon output lives inside the current GCO capture under RESULTS");
    // Regression from a real session: GCO's former nested GUID path had
    // exactly 260 characters. PresentMon 2.6.0's MAX_PATH writer truncated
    // the extension to "PresentMon.cs" despite capturing valid frame data.
    var syntheticDeepRoot = @"C:\" + new string('p', 146); // 149 chars
    var deepSessionId = Guid.NewGuid().ToString("N");
    var obsoletePath = Path.Combine(
        CollectedCaptureStore.SessionFolder(syntheticDeepRoot, deepSessionId),
        "FrameTime", new string('a', 32), "PresentMon.csv");
    Require(obsoletePath.Length == 260,
        "reproduce 260-char MAX_PATH that truncated the captured PresentMon.csv extension");
    var safeDeepCsv = PresentMonLifecyclePolicy.NewSessionCsv(syntheticDeepRoot, deepSessionId);
    Require(safeDeepCsv.Length <= PresentMonLifecyclePolicy.MaxSafeOutputPathLength &&
        safeDeepCsv.EndsWith("PresentMon.csv", StringComparison.OrdinalIgnoreCase) &&
        safeDeepCsv.Contains(Path.Combine("GCO-Capture-" + deepSessionId, "FrameTime")),
        "source generator uses short unique attempt paths within safe native MAX_PATH budget");
    Require(PresentMonLifecyclePolicy.NewSessionCsv(syntheticDeepRoot, deepSessionId) != safeDeepCsv,
        "multiple captures in the same session do not reuse a frame-time output path");
    var fallbackRoot = @"C:\" + new string('q', 160); // 163 chars
    var fallbackCsv = PresentMonLifecyclePolicy.NewSessionCsv(fallbackRoot, deepSessionId);
    Require(fallbackCsv == Path.Combine(
        CollectedCaptureStore.SessionFolder(fallbackRoot, deepSessionId), "PresentMon.csv"),
        "long installation paths fall back to session-root CSV rather than truncating");
    var unsafeCsv = Path.Combine(
        CollectedCaptureStore.SessionFolder(@"C:\" + new string('r', 185), deepSessionId),
        "PresentMon.csv");
    var unsafeRefused = false;
    try { PresentMonLifecyclePolicy.StartArguments(unsafeCsv); }
    catch (InvalidDataException) { unsafeRefused = true; }
    Require(unsafeRefused, "native PresentMon start rejects unsafe long CSV paths before ETW session creation");
    unsafeRefused = false;
    try { PresentMonLifecyclePolicy.NewSessionCsv(@"C:\" + new string('s', 185), deepSessionId); }
    catch (InvalidDataException) { unsafeRefused = true; }
    Require(unsafeRefused, "unavoidably long path explicitly refuses instead of silently destroying capture filename");

    var startArgs = PresentMonLifecyclePolicy.StartArguments(automaticCsv);
    var debugArgs = PresentMonLifecyclePolicy.StartArguments(automaticCsv, showConsoleStats: true);
    Require(startArgs.Contains("--no_console_stats") &&
            !debugArgs.Contains("--no_console_stats") &&
            debugArgs.Contains("--output_file") && debugArgs.Contains(automaticCsv) &&
            debugArgs.Contains("--session_name") && debugArgs.Contains("GCO") &&
            !debugArgs.Contains("--terminate_on_proc_exit"),
        "diagnostic console uses the SAME owned PresentMon CSV/session without hidden console stats or competing exit switch");
    var stopArgs = PresentMonLifecyclePolicy.StopArguments();
    Require(startArgs.Contains("--process_name") &&
        startArgs.Contains("Cyberpunk2077.exe") &&
        startArgs.Contains("--qpc_time") &&
        !startArgs.Contains("--date_time") &&
        startArgs.Contains("--no_track_input") &&
        startArgs.Contains("--stop_existing_session") &&
        startArgs.Contains("--output_file") &&
        startArgs.Contains(automaticCsv) &&
        !startArgs.Contains("--hotkey") &&
        !startArgs.Contains("--terminate_on_proc_exit"),
        "GCO owns PresentMon exit; no competing native process-exit handler or F11 hook");
    Require(stopArgs.SequenceEqual(new[]
        { "--terminate_existing_session", "--session_name", PresentMonLifecyclePolicy.SessionName }),
        "Collect must gracefully terminate the named ETW session");
    Require(PresentMonLifecyclePolicy.StopExitAccepted(0, 1) &&
        PresentMonLifecyclePolicy.StopExitAccepted(7, 0) &&
        !PresentMonLifecyclePolicy.StopExitAccepted(7, 1) &&
        !PresentMonLifecyclePolicy.StopExitAccepted(2, 0),
        "PresentMon session-not-found code 7 is safe only without a running owned process");
    Directory.CreateDirectory(Path.GetDirectoryName(automaticCsv)!);
    var frameCsvBody = "Application,CPUStartDateTime,MsBetweenPresents,MsInPresentAPI\r\n" +
        "Cyberpunk2077.exe,2026-11-05T22:40:00.1234567,16.6,0.5\r\n" +
        "Cyberpunk2077.exe,2026-11-05T22:40:00.1404567,17.0,0.3\r\n";
    File.WriteAllText(automaticCsv, frameCsvBody);
    Require(PresentMonLifecyclePolicy.CountVerifiedFrames(automaticCsv) == 2,
        "frame-time evidence has the expected clock column and real Cyberpunk rows");

    // Crash/recovery logs are not capture proof and must not flood RESULTS.
    var diagnosticsGame = Path.Combine(root, "DiagnosticsTestGame");
    var diagnosticsCet = Path.Combine(diagnosticsGame, "bin", "x64",
        "plugins", "cyber_engine_tweaks");
    Directory.CreateDirectory(diagnosticsCet);
    File.WriteAllText(Path.Combine(diagnosticsCet, "scripting.log"),
        "game startup error; no F11 capture");
    var diagnosticsPackage = Path.Combine(root, "DiagnosticsTestGCO");
    var diagnostics = ProfilerCrashEvidence.Preserve(
        diagnosticsPackage, diagnosticsGame);
    Require(diagnostics.FileCount == 1 &&
        Path.GetRelativePath(Path.Combine(diagnosticsPackage, "RESULTS"),
            diagnostics.Folder).StartsWith(
                "Diagnostics" + Path.DirectorySeparatorChar) &&
        File.Exists(Path.Combine(diagnostics.Folder, "CET", "scripting.log")) &&
        File.Exists(Path.Combine(diagnostics.Folder, "evidence.json")) &&
        File.Exists(Path.Combine(diagnosticsCet, "scripting.log")),
        "recovery diagnostics are preserved separately without deleting game logs");

    // Human-readable capture folders have no GUID suffix; collection.json
    // binds each date/time folder to the immutable attempt ID and game root.
    var datedPackage = Path.Combine(root, "DatedCapturePackage");
    var datedGame = Path.Combine(root, "DatedCaptureGame");
    Directory.CreateDirectory(datedGame);
    var datedId = Guid.NewGuid().ToString("N");
    var startedLocal = DateTimeOffset.Now;
    var datedFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, datedId, startedLocal, datedGame);
    var readableName = "GCO-Capture-" +
        startedLocal.ToLocalTime().ToString("ddMMyyyy_HHmmss",
            System.Globalization.CultureInfo.InvariantCulture);
    Require(Path.GetFileName(datedFolder) == readableName &&
        CollectedCaptureStore.SessionFolder(datedPackage, datedId) == datedFolder &&
        CollectedCaptureStore.UsesDatedLayout(datedPackage, datedId) &&
        CollectedCaptureStore.UsesFlatLayout(datedPackage, datedId) &&
        !Path.GetFileName(datedFolder).Contains(datedId),
        "new folder has exact local DDMMYYYY_HHMMSS name and no random suffix");
    Require(CollectedCaptureStore.Read(datedPackage, datedGame, datedId) is
            { CollectionAttempted: false, Cet: null, Redscript: null },
        "fresh timestamp-only session has durable identity before PresentMon starts");
    var duplicateDatedRefused = false;
    try { CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, Guid.NewGuid().ToString("N"), startedLocal, datedGame); }
    catch (InvalidDataException) { duplicateDatedRefused = true; }
    Require(duplicateDatedRefused,
        "timestamp collision must refuse rather than invent a suffix or overwrite evidence");
    var datedCsv = PresentMonLifecyclePolicy.NewSessionCsv(datedPackage, datedId);
    Require(datedCsv == Path.Combine(datedFolder, "PresentMon", "PresentMon.csv") &&
        datedCsv.Length <= PresentMonLifecyclePolicy.MaxSafeOutputPathLength,
        "new PresentMon output is flat; no nested FrameTime/random directory");
    Directory.CreateDirectory(Path.GetDirectoryName(datedCsv)!);
    File.WriteAllText(datedCsv, frameCsvBody);
    Require(PresentMonLifecyclePolicy.CountVerifiedFrames(datedCsv) == 2,
        "flat PresentMon directory contains verifiable Cyberpunk frame rows");
    var duplicateCsvRefused = false;
    try { PresentMonLifecyclePolicy.NewSessionCsv(datedPackage, datedId); }
    catch (InvalidDataException) { duplicateCsvRefused = true; }
    Require(duplicateCsvRefused, "flat PresentMon capture cannot silently overwrite a CSV");
    var datedCet = CollectedCaptureStore.CopyOwner(
        datedPackage, datedGame, datedId, BackendKind.Cet, cetSource);
    var datedRed = CollectedCaptureStore.CopyOwner(
        datedPackage, datedGame, datedId, BackendKind.Grsp, redSource);
    Require(datedCet.Cet is not null && datedRed.Redscript is not null &&
        File.Exists(Path.Combine(datedFolder, "G-CET", "CET_Summary.json")) &&
        File.Exists(Path.Combine(datedFolder, "G-REDscript", "GRSP_Summary.json")),
        "native owner archives appear as G-CET and G-REDscript siblings");
    var commonWindow = PresentMonCaptureAlignment.RequireOverlap(
        datedPackage, CollectedCaptureStore.Read(datedPackage, datedGame, datedId,
            verifyHashes: true));
    Require(commonWindow.StartUnixMs == sampleUnix + 110 &&
        commonWindow.EndUnixMs == sampleUnix + 850 &&
        commonWindow.GrspStartQpc == qpcOrigin + 110 * fixtureTicksPerMs &&
        commonWindow.GrspStopQpc == qpcOrigin + 850 * fixtureTicksPerMs,
        "actual CET CAPTURE_START+PAUSE and GRSP START+STOP_REQUEST QPC+Unix markers determine one verified interval");
    // New captures use monotonic QPC. The older 2.6.0 --date_time output
    // incorrectly double-converts local time on some Windows installations.
    // These numeric ticks are correct regardless of the runner's timezone.
    var qpcEarly = qpcOrigin + 50 * fixtureTicksPerMs;
    var qpcIncludedA = qpcOrigin + 1_234_560; // 123.456 ms
    var qpcIncludedB = qpcOrigin + 500 * fixtureTicksPerMs;
    var qpcLate = qpcOrigin + 950 * fixtureTicksPerMs;
    var rawDatedCsv = "Application,CPUStartQPC,MsBetweenPresents,MsInPresentAPI\r\n" +
        $"Cyberpunk2077.exe,{qpcEarly},16.6,0.5\r\n" +
        $"Cyberpunk2077.exe,{qpcIncludedA},16.6,0.5\r\n" +
        $"Other.exe,{qpcOrigin + 200 * fixtureTicksPerMs},8.2,0.5\r\n" +
        $"Cyberpunk2077.exe,{qpcIncludedB},17.0,0.3\r\n" +
        $"Cyberpunk2077.exe,{qpcLate},17.0,0.3\r\n";
    File.WriteAllText(datedCsv, rawDatedCsv);
    var datedMon = CollectedCaptureStore.CollectPresentMon(
        datedPackage, datedGame, datedId, datedCsv, commonWindow);
    Require(GcoPresentMonFrameEvidence.Optional(datedPackage, datedMon, out var missingPresent) is null &&
        missingPresent?.Contains("TimeInQPC") == true,
        "an intact aligned CSV without present-event QPC cannot block independent owner results");
    RejectPm("optional chronology never downgrades a hash failure",
        () => GcoPresentMonFrameEvidence.Optional(datedPackage, datedMon with
        { FrameTimeEvidence = datedMon.FrameTimeEvidence! with { Sha256 = new string('0', 64) } }, out _));
    var filtered = File.ReadAllText(datedCsv);
    Require(datedMon.FrameTimeEvidence?.Path == "PresentMon/PresentMon.csv" &&
        datedMon.PresentMonOverlapStartUnixMs == commonWindow.StartUnixMs &&
        datedMon.PresentMonOverlapEndUnixMs == commonWindow.EndUnixMs &&
        datedMon.PresentMonAlignedFrames == 2 &&
        filtered.Contains(qpcIncludedA.ToString(System.Globalization.CultureInfo.InvariantCulture)) &&
        filtered.Contains(qpcIncludedB.ToString(System.Globalization.CultureInfo.InvariantCulture)) &&
        !filtered.Contains(qpcEarly.ToString(System.Globalization.CultureInfo.InvariantCulture)) &&
        !filtered.Contains(qpcLate.ToString(System.Globalization.CultureInfo.InvariantCulture)) &&
        !filtered.Contains("Other.exe") &&
        CollectedCaptureStore.Read(datedPackage, datedGame, datedId,
            verifyHashes: true).HasAny,
        "GCO indexes only the shared CET/GRSP F11 interval and actual Cyberpunk frames");
    Require(PresentMonCaptureAlignment.TrimToOverlap(
            datedPackage, datedCsv, commonWindow) == 2 &&
        File.ReadAllText(datedCsv) == filtered,
        "repeated frame window filtering is idempotent");
    var noOverlapRejected = false;
    try
    {
        PresentMonCaptureAlignment.TrimToOverlap(datedPackage, datedCsv,
            commonWindow with
            { StartUnixMs = sampleUnix + 2000, EndUnixMs = sampleUnix + 2500 });
    }
    catch (InvalidDataException) { noOverlapRejected = true; }
    Require(noOverlapRejected && File.ReadAllText(datedCsv) == filtered,
        "no overlapping QPC frames must preserve the original CSV and reject fake correlation");
    var missingClockRefused = false;
    try
    {
        PresentMonCaptureAlignment.TrimToOverlap(datedPackage, datedCsv,
            new NativeCaptureWindow(commonWindow.StartUnixMs, commonWindow.EndUnixMs));
    }
    catch (InvalidDataException) { missingClockRefused = true; }
    Require(missingClockRefused && File.ReadAllText(datedCsv) == filtered,
        "QPC frame capture without matching GRSP QPC anchors is refused without modifying original CSV");
    // Keep historical properly-localized --date_time evidence readable for
    // legacy sessions, without ever applying a fixed country or DST offset.
    Require(PresentMonCaptureAlignment.TrimToOverlap(
            pmRoot, automaticCsv, new NativeCaptureWindow(sampleUnix + 110, sampleUnix + 850)) == 2,
        "legacy locally formatted PresentMon CSV remains supported under its actual package root");
    var nativeWindowRejected = false;
    try { PresentMonCaptureAlignment.RequireOverlap(
        datedPackage, datedRed with { Cet = null }); }
    catch (InvalidDataException) { nativeWindowRejected = true; }
    Require(nativeWindowRejected, "missing native F11 owner cannot authorize PresentMon correlation");
    var datedCollected = CollectedCaptureStore.MarkCollectionAttempted(
        datedPackage, datedGame, datedId, presentMonStopped: true);
    Require(!CollectedCaptureStore.DiscardUncollected(datedPackage, datedGame, datedId) &&
        File.Exists(datedCsv),
        "COLLECT preserves all captured domains even after the game crashes");
    CollectedCaptureStore.MarkRestored(datedPackage, datedCollected,
        skipCet: false, skipRedscript: false, skipFrameTime: false);
    Require(CollectedCaptureStore.ReadRestored(datedPackage, datedGame, datedId) is
            { Restored: true, Cet: not null, Redscript: not null },
        "dated capture can be reopened after owner restore deleted recovery journal");
    CollectedCaptureStore.RememberRestored(datedPackage, datedGame, datedId);
    Require(CollectedCaptureStore.ReadLastRestored(datedPackage, datedGame) is
            { Restored: true, Cet: not null, Redscript: not null } &&
        CollectedCaptureStore.ReadLastRestored(datedPackage,
            Path.Combine(root, "OtherGame")) is null,
        "reopening Analyze restores the last verified workspace for the same game only");
    CollectedCaptureStore.ForgetLastRestored(datedPackage);
    Require(CollectedCaptureStore.ReadLastRestored(datedPackage, datedGame) is null &&
            File.Exists(datedCsv) && Directory.Exists(datedFolder),
        "explicit Restore clears only old Analyze navigation, never permanent collected evidence");

    // Every fresh launch may discard the preceding GCO-only uncollected
    // attempt, but never any explicit Collect or manually added evidence.
    var abandonedId = Guid.NewGuid().ToString("N");
    var abandonedFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, abandonedId, startedLocal.AddSeconds(1), datedGame);
    var abandonedCsv = PresentMonLifecyclePolicy.NewSessionCsv(datedPackage, abandonedId);
    Directory.CreateDirectory(Path.GetDirectoryName(abandonedCsv)!);
    File.WriteAllText(abandonedCsv, frameCsvBody);
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(abandonedCsv)!,
        "PresentMon-controller.json"), "{\\\"ok\\\":true}");
    Require(CollectedCaptureStore.DiscardUncollected(
            datedPackage, datedGame, abandonedId) &&
        !Directory.Exists(abandonedFolder) && File.Exists(datedCsv),
        "a deliberate new game launch deletes only uncollected GCO output, preserving completed captures");

    // Closing GCO and the managed WPF GUI does not mutate the session.
    // A new GCO process recovers the identical capture and PresentMon data.
    var pendingId = Guid.NewGuid().ToString("N");
    var pendingFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, pendingId, startedLocal.AddSeconds(4), datedGame);
    var pendingCsv = PresentMonLifecyclePolicy.NewSessionCsv(datedPackage, pendingId);
    Directory.CreateDirectory(Path.GetDirectoryName(pendingCsv)!);
    File.WriteAllText(pendingCsv, frameCsvBody);
    var pendingController = Path.Combine(Path.GetDirectoryName(pendingCsv)!,
        "PresentMon-controller.json");
    File.WriteAllText(pendingController, "controller result fixture");
    var pendingJournal = Path.Combine(datedPackage, "RESULTS", "GCO-active-profile-session.json");
    File.WriteAllText(pendingJournal, System.Text.Json.JsonSerializer.Serialize(new
    {
        gameRoot = Path.GetFullPath(datedGame), stage = "capture-attempt",
        sessionId = pendingId
    }));
    var reopened = new UnifiedProfilerWorkflow(datedPackage);
    Require(reopened.ReadRecoverySessionId(datedGame) == pendingId &&
        reopened.HasCaptureAttempt(datedGame) &&
        reopened.ReadCollected(datedGame) is
            { CollectionAttempted: false, FrameTimeCsv: null } &&
        !CaptureAdmissionPolicy.CanCollect(true, true, installedNoCapture,
            reopened.ReadCollected(datedGame)) &&
        File.Exists(pendingCsv) && File.Exists(pendingController) &&
        File.Exists(pendingJournal),
        "WPF restart preserves pending capture and PresentMon scratch without enabling Collect from frame data alone");
    // Only user-approved Capture Again (not close) may destroy this scope.
    Require(CollectedCaptureStore.DiscardUncollected(datedPackage, datedGame, pendingId) &&
        !Directory.Exists(pendingFolder) && File.Exists(datedCsv) &&
        File.Exists(pendingJournal),
        "Capture Again discards old temporary output without deleting permanent prior captures");
    File.Delete(pendingJournal);

    // Capture Again uses ONLY the journaled GCO attempt for disposition; no
    // completed F11 output, archive or prior Collect is needed to discard it.
    var resetPackage = Path.Combine(root, "ExplicitReset");
    var resetGame = Path.Combine(root, "ExplicitResetGame");
    Directory.CreateDirectory(resetGame);
    var resetAttempt = Guid.NewGuid().ToString("N");
    var resetFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        resetPackage, resetAttempt, startedLocal.AddSeconds(5), resetGame);
    var resetCsv = PresentMonLifecyclePolicy.NewSessionCsv(resetPackage, resetAttempt);
    Directory.CreateDirectory(Path.GetDirectoryName(resetCsv)!);
    File.WriteAllText(resetCsv, frameCsvBody);
    var resetJournal = Path.Combine(resetPackage, "RESULTS", "GCO-active-profile-session.json");
    File.WriteAllText(resetJournal, System.Text.Json.JsonSerializer.Serialize(new
    {
        gameRoot = Path.GetFullPath(resetGame), stage = "capture-attempt",
        sessionId = resetAttempt
    }));
    var resetWorkflow = new UnifiedProfilerWorkflow(resetPackage);
    Require(resetWorkflow.HasCaptureAttempt(resetGame) &&
        resetWorkflow.AbandonCurrentUncollected(resetGame) &&
        !Directory.Exists(resetFolder) &&
        !resetWorkflow.HasCaptureAttempt(resetGame) &&
        resetWorkflow.HasRecoveryJournal,
        "Capture Again discards pending CET/REDscript/PresentMon output without F11 or Collect proof");
    var replacementId = resetWorkflow.BeginCaptureAttempt(resetGame);
    Require(replacementId != resetAttempt &&
        resetWorkflow.HasCaptureAttempt(resetGame) &&
        CollectedCaptureStore.SessionFolder(resetPackage, replacementId) != resetFolder &&
        !Directory.Exists(resetFolder),
        "a discarded attempt cannot contribute stale results to its new capture identity");

    var activePath = Path.Combine(CollectedCaptureStore.SessionFolder(resetPackage, replacementId), "collection.json");
    var originalIndex = File.ReadAllText(activePath);
    File.Delete(activePath);
    bool missingRejected = false;
    try { resetWorkflow.ReadCollected(resetGame); }
    catch (InvalidDataException) { missingRejected = true; }
    Require(missingRejected, "a missing bound index cannot become a fresh attempt");
    File.WriteAllText(activePath, originalIndex);
    resetWorkflow.DiscardActiveRun();
    var discardedRun = resetWorkflow.ReadCollected(resetGame);
    var completeLive = new LiveProfilerState("PROFILER_ACTIVE", true, true, "INSTALLED_CURRENT", true, true);
    Require(CaptureAdmissionPolicy.ShouldResetClosedAttempt(completeLive, discardedRun) &&
        discardedRun?.Discarded == true && resetWorkflow.HasRecoveryJournal &&
        !CaptureAdmissionPolicy.CanCollect(true, true, completeLive, discardedRun, true, true),
        "explicit discard invalidates recording without releasing restoration ownership");
    bool refusedDiscard = false;
    try { resetWorkflow.RecordCollectInvoked(resetGame); }
    catch (InvalidOperationException) { refusedDiscard = true; }
    Require(refusedDiscard, "discarded capture cannot be collected after reopen");

    // The existing one-UAC PresentMon controller must be able to start the
    // next recording BEFORE the old uncollected session journal is retired.
    var precreatedId = Guid.NewGuid().ToString("N");
    var precreatedFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        resetPackage, precreatedId, startedLocal.AddSeconds(8), resetGame);
    var precreatedCsv = PresentMonLifecyclePolicy.NewSessionCsv(resetPackage, precreatedId);
    Require(resetWorkflow.ReadRecoverySessionId(resetGame) == replacementId &&
        File.Exists(Path.Combine(precreatedFolder, "collection.json")) &&
        precreatedCsv.StartsWith(precreatedFolder, StringComparison.OrdinalIgnoreCase),
        "fresh PresentMon destination can be prepared without superseding the active journal");
    Require(resetWorkflow.AbandonCurrentUncollected(resetGame),
        "verified old writer stop permits retirement of old unsealed scratch");
    var adoptedId = resetWorkflow.BeginCaptureAttempt(
        resetGame, preparedSessionId: precreatedId);
    Require(adoptedId == precreatedId &&
        resetWorkflow.ReadRecoverySessionId(resetGame) == precreatedId &&
        Directory.Exists(precreatedFolder) &&
        CollectedCaptureStore.Read(resetPackage, resetGame, precreatedId).Cet is null,
        "GCO adopts the pre-provisioned NEW PresentMon path after old scope shutdown");
    Require(resetWorkflow.AbandonCurrentUncollected(resetGame),
        "prepared uncollected capture remains disposable on the next user START");
    var missingPreparedRejected = false;
    try { resetWorkflow.BeginCaptureAttempt(
        resetGame, preparedSessionId: Guid.NewGuid().ToString("N")); }
    catch (InvalidDataException) { missingPreparedRejected = true; }
    Require(missingPreparedRejected && !resetWorkflow.HasCaptureAttempt(resetGame),
        "a missing prepared capture cannot replace the verified installation journal");

    var failedCollectId = Guid.NewGuid().ToString("N");
    var failedCollectFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, failedCollectId, startedLocal.AddSeconds(2), datedGame);
    CollectedCaptureStore.MarkCollectionAttempted(
        datedPackage, datedGame, failedCollectId, presentMonStopped: false);
    var failedCollectCsv = PresentMonLifecyclePolicy.NewSessionCsv(
        datedPackage, failedCollectId);
    Directory.CreateDirectory(Path.GetDirectoryName(failedCollectCsv)!);
    File.WriteAllText(failedCollectCsv, frameCsvBody);
    Require(!CollectedCaptureStore.DiscardUncollected(
            datedPackage, datedGame, failedCollectId) &&
        File.Exists(failedCollectCsv) && Directory.Exists(failedCollectFolder),
        "a sealed or failed-stop collection cannot be silently discarded on restart");

    var manualId = Guid.NewGuid().ToString("N");
    var manualFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        datedPackage, manualId, startedLocal.AddSeconds(3), datedGame,
        cetReadyBeforeAttempt: true, redscriptReadyBeforeAttempt: true);
    File.WriteAllText(Path.Combine(manualFolder, "notes.txt"), "not GCO output");
    var unknownPreserved = false;
    try { CollectedCaptureStore.DiscardUncollected(datedPackage, datedGame, manualId); }
    catch (InvalidDataException) { unknownPreserved = true; }
    Require(unknownPreserved && File.Exists(Path.Combine(manualFolder, "notes.txt")) &&
        CollectedCaptureStore.Read(datedPackage, datedGame, manualId) is
            { CetReadyBeforeAttempt: true, RedscriptReadyBeforeAttempt: true },
        "unknown manually added files are preserved; pre-existing native proof is quarantined");

    // Previous CI #257 dated+GUID folders are still readable unmodified.
    var oldDatedId = Guid.NewGuid().ToString("N");
    var oldDatedFolder = Path.Combine(datedPackage, "RESULTS",
        "GCO-Capture-20261110-105959-" + oldDatedId);
    Directory.CreateDirectory(oldDatedFolder);
    File.WriteAllText(Path.Combine(oldDatedFolder, "collection.json"),
        System.Text.Json.JsonSerializer.Serialize(
            new CollectedCaptureIndex(oldDatedId, datedGame, null, null, null)));
    Require(CollectedCaptureStore.SessionFolder(datedPackage, oldDatedId) == oldDatedFolder &&
        CollectedCaptureStore.DomainFolder(datedPackage, oldDatedId, "REDscript") ==
            Path.Combine(oldDatedFolder, "G-RED") &&
        PresentMonLifecyclePolicy.NewSessionCsv(datedPackage, oldDatedId)
            .Contains("PresentMon" + Path.DirectorySeparatorChar),
        "CI #257 date-plus-ID sessions retain their original layout");
    Require(!CollectedCaptureStore.UsesDatedLayout(package, sessionId) &&
        CollectedCaptureStore.SessionFolder(package, sessionId).EndsWith(
            "GCO-Capture-" + sessionId, StringComparison.Ordinal) &&
        Directory.Exists(CollectedCaptureStore.DomainFolder(package, sessionId, "CET")),
        "legacy GUID-only captures remain readable without migration");
    var duplicateOld = Path.Combine(datedPackage, "RESULTS",
        "GCO-Capture-20261111-105958-" + datedId);
    Directory.CreateDirectory(duplicateOld);
    var conflictRefused = false;
    try { CollectedCaptureStore.SessionFolder(datedPackage, datedId); }
    catch (InvalidDataException) { conflictRefused = true; }
    Require(conflictRefused, "duplicate session identity refuses mixing dated and legacy captures");
    Directory.Delete(duplicateOld);

    var frameOnlyId = Guid.NewGuid().ToString("N");
    var frameOnlyCsv = PresentMonLifecyclePolicy.NewSessionCsv(pmRoot, frameOnlyId);
    Directory.CreateDirectory(Path.GetDirectoryName(frameOnlyCsv)!);
    File.WriteAllText(frameOnlyCsv, frameCsvBody);
    var pmGame = Path.Combine(root, "FrameOnlyGame");
    Directory.CreateDirectory(pmGame);
    var onlyMon = CollectedCaptureStore.CollectPresentMon(pmRoot, pmGame, frameOnlyId, frameOnlyCsv);
    Require(onlyMon.HasAny && onlyMon.Cet is null && onlyMon.Redscript is null &&
        onlyMon.FrameTimeCsv == frameOnlyCsv && onlyMon.FrameTimeEvidence?.Bytes > 80,
        "a valid PresentMon-only recording can be collected independently of CET and REDscript");
    Require(CollectedCaptureStore.Read(pmRoot, pmGame, frameOnlyId, verifyHashes: true)
        .FrameTimeEvidence is not null,
        "PresentMon evidence persists in session index with verified SHA-256");
    File.AppendAllText(frameOnlyCsv, "tamper");
    var pmChangedRejected = false;
    try { CollectedCaptureStore.Read(pmRoot, pmGame, frameOnlyId, verifyHashes: true); }
    catch (InvalidDataException) { pmChangedRejected = true; }
    Require(pmChangedRejected, "modified PresentMon CSV fails session hash verification");
    var wrongProcessCsv = PresentMonLifecyclePolicy.NewSessionCsv(pmRoot, Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.GetDirectoryName(wrongProcessCsv)!);
    File.WriteAllText(wrongProcessCsv, frameCsvBody.Replace("Cyberpunk2077.exe", "NotCyberpunk.exe"));
    var wrongProcessRejected = false;
    try { PresentMonLifecyclePolicy.CountVerifiedFrames(wrongProcessCsv); }
    catch (InvalidDataException) { wrongProcessRejected = true; }
    Require(wrongProcessRejected, "non-Cyberpunk CSV cannot satisfy frame-time capture");

    // A user who attempted Collect without a valid F11 native capture may
    // have a hash-indexed PresentMon CSV, but that is still disposable scratch.
    // Capture Again must not get trapped by its presence or reuse stale rows.
    var replayRoot = Path.Combine(root, "ReplayScratch");
    var replayGame = Path.Combine(root, "ReplayGame");
    Directory.CreateDirectory(replayGame);
    var replayId = Guid.NewGuid().ToString("N");
    var replayFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        replayRoot, replayId, new DateTimeOffset(2026, 11, 13, 19, 15, 0,
            TimeSpan.FromHours(1)), replayGame);
    var replayCsv = Path.Combine(replayFolder, "PresentMon", "PresentMon.csv");
    Directory.CreateDirectory(Path.GetDirectoryName(replayCsv)!);
    File.WriteAllText(replayCsv, frameCsvBody);
    var replayIndexed = CollectedCaptureStore.CollectPresentMon(
        replayRoot, replayGame, replayId, replayCsv);
    Require(replayIndexed.FrameTimeCsv == replayCsv &&
        !replayIndexed.CollectionAttempted &&
        CollectedCaptureStore.DiscardUncollected(replayRoot, replayGame, replayId) &&
        !Directory.Exists(replayFolder),
        "hash-indexed PresentMon-only evidence remains discardable before successful Collect");

    // A crashed collector can leave one validated native copy in the temp
    // attempt but no committed collection marker. Capture Again may remove it.
    var interruptedId = Guid.NewGuid().ToString("N");
    var interruptedFolder = CollectedCaptureStore.CreateDatedSessionFolder(
        replayRoot, interruptedId, new DateTimeOffset(2026, 11, 13, 19, 15, 1,
            TimeSpan.FromHours(1)), replayGame);
    var interrupted = CollectedCaptureStore.CopyOwner(replayRoot, replayGame,
        interruptedId, BackendKind.Cet, cetSource);
    Require(interrupted.Cet is not null && !interrupted.CollectionAttempted &&
        CollectedCaptureStore.DiscardUncollected(replayRoot, replayGame, interruptedId) &&
        !Directory.Exists(interruptedFolder),
        "partially copied but unsealed native archive is discardable only on an explicit new run");

    // A managed collector can finish writing its temporary owner archive,
    // then WPF can be terminated before it copies/marks the final session.
    // Reopening must recover the SAME session identity from that stage.
    var stagedId = Guid.NewGuid().ToString("N");
    var stagedIndex = CollectedCaptureStore.CreateDatedSessionFolder(
        replayRoot, stagedId, new DateTimeOffset(2026, 11, 13, 19, 15, 2,
            TimeSpan.FromHours(1)), replayGame);
    var stagedRoot = Path.Combine(replayRoot, "RESULTS", ".staging", stagedId);
    var stagedOwner = Path.Combine(stagedRoot, "CET", "CET-20261113-191502");
    Directory.CreateDirectory(stagedOwner);
    File.Copy(Path.Combine(cetSource, "CET_Summary.json"),
        Path.Combine(stagedOwner, "CET_Summary.json"));
    var replayJournal = Path.Combine(replayRoot, "RESULTS",
        "GCO-active-profile-session.json");
    File.WriteAllText(replayJournal, System.Text.Json.JsonSerializer.Serialize(new
    {
        gameRoot = Path.GetFullPath(replayGame),
        stage = "capture-attempt",
        sessionId = stagedId
    }));
    var replayWorkflow = new UnifiedProfilerWorkflow(replayRoot);
    Require(replayWorkflow.HasPendingStagedNativeArchive(replayGame) &&
        !replayWorkflow.HasPendingStagedNativeArchive(Path.Combine(root, "OtherGame")),
        "completed owner stage survives GUI crash and belongs only to its current session");

    var unknownStageFile = Path.Combine(stagedRoot, "manual.txt");
    File.WriteAllText(unknownStageFile, "not GCO data");
    var stagingRefused = false;
    try { replayWorkflow.AbandonCurrentUncollected(replayGame); }
    catch (InvalidDataException) { stagingRefused = true; }
    Require(stagingRefused && File.Exists(unknownStageFile) &&
        File.Exists(replayJournal) && Directory.Exists(stagedIndex),
        "unknown staging data prevents discard without mutating the pending journal");
    File.Delete(unknownStageFile);
    Require(replayWorkflow.AbandonCurrentUncollected(replayGame) &&
        !Directory.Exists(stagedRoot) && !Directory.Exists(stagedIndex) &&
        !replayWorkflow.HasCaptureAttempt(replayGame),
        "Capture Again safely removes the current unsealed owner stage and resets journal");

    Require(!ComponentBundleVerifier.Inspect(bundleDir).Detail.Contains("schema invalid"),
        "full payload manifest has current schema");
    File.AppendAllText(cetBundleExe, "tamper");
    Require(!ComponentBundleVerifier.Inspect(bundleDir).Ready,
        "component drift disables installer");


    // MO2 source resolution: highest-priority enabled package wins and the game is a
    // low-priority physical layer. Capture inventories are not used as installation data.
    var mo2InstanceDir = Path.Combine(root, "ModOrganizer");
    var mo2Base = Path.Combine(root, "MO2-Storage");
    var mo2Mods = Path.Combine(mo2Base, "mods");
    var mo2Profiles = Path.Combine(mo2Base, "profiles");
    var activeProfile = Path.Combine(mo2Profiles, "Active");
    Directory.CreateDirectory(mo2InstanceDir);
    Directory.CreateDirectory(activeProfile);
    Directory.CreateDirectory(mo2Mods);
    File.WriteAllText(Path.Combine(mo2InstanceDir, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=../MO2-Storage\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\noverwrite_directory=%BASE_DIR%/overwrite\n");
    File.WriteAllText(Path.Combine(activeProfile, "modlist.txt"),
        "#highest priority first\n+High\n-LegacyDisabled\n+Low\n+Divider_separator\n");
    var highCet = Path.Combine(mo2Mods, "High", "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods", "CyberTrials");
    var lowCet = Path.Combine(mo2Mods, "Low", "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods", "CyberTrials");
    Directory.CreateDirectory(highCet);
    Directory.CreateDirectory(lowCet);
    File.WriteAllText(Path.Combine(highCet, "init.lua"), "high-priority");
    File.WriteAllText(Path.Combine(lowCet, "init.lua"), "low-priority");
    var disabledCet = Path.Combine(mo2Mods, "LegacyDisabled", "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods", "Legacy");
    Directory.CreateDirectory(disabledCet);
    File.WriteAllText(Path.Combine(disabledCet, "init.lua"), "disabled");
    var highRed = Path.Combine(mo2Mods, "High", "r6", "scripts", "shared.reds");
    var lowRed = Path.Combine(mo2Mods, "Low", "r6", "scripts", "shared.reds");
    Directory.CreateDirectory(Path.GetDirectoryName(highRed)!);
    Directory.CreateDirectory(Path.GetDirectoryName(lowRed)!);
    File.WriteAllText(highRed, "high redscript");
    File.WriteAllText(lowRed, "low redscript");
    var mo2Plugin = Path.Combine(mo2Mods, "High", "red4ext", "plugins", "SomePlugin.dll");
    Directory.CreateDirectory(Path.GetDirectoryName(mo2Plugin)!);
    File.WriteAllText(mo2Plugin, "native component");

    var mo2 = Mo2SourceInspector.Discover(mo2InstanceDir);
    Require(mo2.Recognized && mo2.Profiles.SequenceEqual(["Active"]), "MO2 INI paths/profiles parsed");
    Require(mo2.ModsDirectory == mo2Mods && mo2.ProfilesDirectory == mo2Profiles,
        "MO2 separate storage paths resolve without copying mods");
    Require(mo2.SelectedModlistPath("Active") == Path.Combine(activeProfile, "modlist.txt"),
        "MO2 modlist location derived from INI profiles directory and selected profile");
    Require(mo2.SelectedModlistPath("Unknown") is null,
        "unknown MO2 profile cannot resolve to an invented modlist");
    var noSelectedProfile = Mo2SourceInspector.Resolve(root, mo2, "Missing");
    Require(noSelectedProfile.Ready && noSelectedProfile.GameOnlyFallback &&
        !noSelectedProfile.ProfileVerified &&
        noSelectedProfile.EffectiveFiles.Values.All(file => !file.FromMo2),
        "unknown MO2 profile never admits any MO2-managed files; physical game remains available");
    Require(!Mo2SourceInspector.Resolve(null, mo2, "Active").Ready,
        "MO2 source package alone cannot establish the current game root");

    var selectedStack = Mo2SourceInspector.Resolve(root, mo2, "Active");
    Require(selectedStack.Ready && selectedStack.EnabledPackages == 2,
        "only enabled valid MO2 package names enter active loose-file stack");
    Require(selectedStack.CetOwners == 2 && selectedStack.HasZeroEngine,
        "source-resolved stack preserves physical 0-Engine and counts winning CET init.lua");
    Require(selectedStack.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/CyberTrials/init.lua") == Path.GetFullPath(Path.Combine(highCet, "init.lua")),
        "highest-priority MO2 package wins when two enabled packages provide same CET file");
    Require(selectedStack.Winner("r6/scripts/shared.reds") == Path.GetFullPath(highRed),
        "REDscript conflicts follow MO2 modlist highest-priority-first order");
    Require(selectedStack.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/Legacy/init.lua") is null,
        "disabled mod excluded even though physical package remains installed in MO2 storage");
    Require(selectedStack.RedscriptFiles >= 2 && selectedStack.Red4extFiles == 1,
        "MO2 REDscript and red4ext loose-file trees are inventoried");
    Require(selectedStack.ShadowedFiles >= 2,
        "MO2 file conflicts are tracked without modifying installed sources");
    Require(selectedStack.Warnings.Any(w => w.Contains("RootBuilder")),
        "MO2 candidate inventory never claims proven runtime VFS/RootBuilder compatibility");

    // Physical game files are never discarded when any MO2 packages are active.
    // Only same-path conflicts are won by higher-priority active MO2 layers.
    var directPhysical = Path.Combine(root, "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods", "DirectOwner", "init.lua");
    Directory.CreateDirectory(Path.GetDirectoryName(directPhysical)!);
    File.WriteAllText(directPhysical, "direct owner");
    var physicalConflict = Path.Combine(root, "r6", "scripts", "shared.reds");
    File.WriteAllText(physicalConflict, "physical redscript");
    var physicalExtra = Path.Combine(root, "r6", "scripts", "DirectOnly", "main.reds");
    Directory.CreateDirectory(Path.GetDirectoryName(physicalExtra)!);
    File.WriteAllText(physicalExtra, "direct redscript");
    var withPhysical = Mo2SourceInspector.Resolve(root, mo2, "Active");
    Require(withPhysical.Ready && withPhysical.ProfileVerified && withPhysical.EnabledPackages == 2,
        "enabled MO2 packages remain active on top of a full physical game layer");
    Require(withPhysical.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/DirectOwner/init.lua") ==
        directPhysical && withPhysical.CetOwners == 3,
        "direct CET owner remains in effective stack when other MO2 mods are enabled");
    Require(withPhysical.Winner("r6/scripts/DirectOnly/main.reds") == physicalExtra,
        "direct REDscript file remains visible when MO2 has enabled packages");
    Require(withPhysical.Winner("r6/scripts/shared.reds") == highRed &&
        withPhysical.EffectiveFiles["r6/scripts/shared.reds"].FromMo2,
        "highest-priority MO2 loose file overrides physical game only at the same relative path");
    Require(withPhysical.ShadowedFiles > selectedStack.ShadowedFiles,
        "physical/MO2 conflict contributes to shadowed-file count");

    var overwriteRoot = Path.Combine(mo2Base, "overwrite", "r6", "scripts");
    Directory.CreateDirectory(overwriteRoot);
    File.WriteAllText(Path.Combine(overwriteRoot, "shared.reds"), "MO2 overwrite");
    var withOverwrite = Mo2SourceInspector.Resolve(root, mo2, "Active");
    Require(withOverwrite.Winner("r6/scripts/shared.reds") == Path.Combine(overwriteRoot, "shared.reds"),
        "MO2 Overwrite wins over all enabled package files");
    // Zero enabled MO2 mods: valid modlist, live game still counted.
    // Completely missing modlist: MO2 (including Overwrite) is excluded,
    // but the live game still supplies CET/REDscript/RED4ext files.
    var disabledProfile = Path.Combine(mo2Profiles, "AllDisabled");
    Directory.CreateDirectory(disabledProfile);
    File.WriteAllText(Path.Combine(disabledProfile, "modlist.txt"),
        "# no enabled packages\n-High\n-Low\n");
    var noListProfile = Path.Combine(mo2Profiles, "NoModlist");
    Directory.CreateDirectory(noListProfile);
    var verifiedProfiles = Mo2SourceInspector.Discover(mo2InstanceDir);
    Require(verifiedProfiles.Profiles.Contains("AllDisabled") &&
        verifiedProfiles.Profiles.Contains("NoModlist"),
        "profile choice does not silently exclude an existing profile without modlist.txt");

    var allDisabled = Mo2SourceInspector.Resolve(root, verifiedProfiles, "AllDisabled");
    Require(allDisabled.Ready && allDisabled.ProfileVerified && !allDisabled.GameOnlyFallback &&
        allDisabled.EnabledPackages == 0 && allDisabled.CetOwners >= 2,
        "all-disabled MO2 profile is valid, and the physical CET installation is still scanned");
    Require(allDisabled.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/CyberTrials/init.lua") is null,
        "disabled MO2 CyberTrials is not admitted to game-only content");
    Require(allDisabled.Winner("r6/scripts/DirectOnly/main.reds") == physicalExtra,
        "live game REDscript remains available with all MO2 mods disabled");

    var noModlist = Mo2SourceInspector.Resolve(root, verifiedProfiles, "NoModlist");
    Require(noModlist.Ready && noModlist.GameOnlyFallback &&
        !noModlist.ProfileVerified && noModlist.EnabledPackages == 0,
        "missing modlist is NOT considered verified, but game-only inspection still succeeds");
    Require(noModlist.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/DirectOwner/init.lua") ==
        directPhysical && noModlist.Winner("r6/scripts/DirectOnly/main.reds") == physicalExtra,
        "missing modlist must preserve live game files");
    Require(noModlist.Winner("r6/scripts/shared.reds") == physicalConflict &&
        noModlist.Winner("bin/x64/plugins/cyber_engine_tweaks/mods/CyberTrials/init.lua") is null,
        "missing modlist excludes both MO2 Overwrite and every MO2 package from conflict resolution");
    var unknownProfile = Mo2SourceInspector.Resolve(root, verifiedProfiles, "NotInProfileList");
    Require(unknownProfile.Ready && unknownProfile.GameOnlyFallback &&
        unknownProfile.EffectiveFiles.Values.All(f => !f.FromMo2),
        "unknown profile never admits unselected MO2 files but still scans the direct game");

    var originalValidModlist = File.ReadAllText(Path.Combine(activeProfile, "modlist.txt"));
    try
    {
        File.WriteAllText(Path.Combine(activeProfile, "modlist.txt"), "+../escape\n");
        var malformed = Mo2SourceInspector.Resolve(root, verifiedProfiles, "Active");
        Require(malformed.Ready && malformed.GameOnlyFallback && !malformed.ProfileVerified &&
            malformed.EffectiveFiles.Values.All(file => !file.FromMo2),
            "malformed enabled MO2 paths exclude MO2 completely but preserve live game inventory");
    }
    finally { File.WriteAllText(Path.Combine(activeProfile, "modlist.txt"), originalValidModlist); }

    File.WriteAllText(Path.Combine(mo2InstanceDir, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=%UNKNOWN_VARIABLE%\nprofiles_directory=%BASE_DIR%/profiles\n");
    Require(!Mo2SourceInspector.Discover(mo2InstanceDir).Recognized,
        "unresolved MO2 path variables fail closed, never map to a wrong physical directory");


    // MO2 can live anywhere, with Mods/Profiles/Overwrite on unrelated drives
    // or in arbitrary folders, and the physical game can have NO mods installed.
    var emptyPhysicalGame = Path.Combine(root, "another unrelated game folder");
    Directory.CreateDirectory(Path.Combine(emptyPhysicalGame, "bin", "x64"));
    File.WriteAllText(Path.Combine(emptyPhysicalGame, "bin", "x64", "Cyberpunk2077.exe"), "");
    var mo2Only = Mo2SourceInspector.Resolve(emptyPhysicalGame, mo2, "Active");
    Require(mo2Only.Ready && mo2Only.CetOwners == 1 && !mo2Only.HasZeroEngine,
        "MO2 detects enabled CET mods even when physical game has zero scripts/mods");
    var mo2Framework = Path.Combine(mo2Mods, "High", "bin", "x64", "plugins",
        "cyber_engine_tweaks", "mods", "0-Engine", "init.lua");
    Directory.CreateDirectory(Path.GetDirectoryName(mo2Framework)!);
    File.WriteAllText(mo2Framework, "MO2 engine");
    var mo2OnlyWithEngine = Mo2SourceInspector.Resolve(emptyPhysicalGame, mo2, "Active");
    Require(mo2OnlyWithEngine.HasZeroEngine && mo2OnlyWithEngine.CetOwners == 2,
        "MO2-only 0-Engine source is detected without default physical installation");
    Require(RedscriptModCounter.CountEffective(mo2OnlyWithEngine) == 1,
        "MO2 effective REDscript owner count groups files by winning enabled package");

    // Absolute arbitrary instance storage paths, not assumed within the game root
    // or inside the MO2 executable directory.
    var arbitraryStorage = Path.Combine(root, "Completely random location");
    var arbitraryMods = Path.Combine(arbitraryStorage, "any mods folder");
    var arbitraryProfiles = Path.Combine(arbitraryStorage, "profiles elsewhere");
    var arbitraryOverwrite = Path.Combine(arbitraryStorage, "write anywhere");
    Directory.CreateDirectory(arbitraryMods);
    Directory.CreateDirectory(arbitraryProfiles);
    Directory.CreateDirectory(arbitraryOverwrite);
    Directory.CreateDirectory(Path.Combine(arbitraryProfiles, "Random Profile"));
    File.WriteAllText(Path.Combine(arbitraryProfiles, "Random Profile", "modlist.txt"),
        "+Enabled Elsewhere\n");
    var arbitraryMod = Path.Combine(arbitraryMods, "Enabled Elsewhere", "r6", "scripts", "random.reds");
    Directory.CreateDirectory(Path.GetDirectoryName(arbitraryMod)!);
    File.WriteAllText(arbitraryMod, "external");
    File.WriteAllText(Path.Combine(mo2InstanceDir, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + arbitraryStorage.Replace('\\','/') +
        "\nmod_directory=" + arbitraryMods.Replace('\\','/') +
        "\nprofiles_directory=" + arbitraryProfiles.Replace('\\','/') +
        "\noverwrite_directory=" + arbitraryOverwrite.Replace('\\','/') + "\n");
    var anyLocation = Mo2SourceInspector.Discover(mo2InstanceDir);
    Require(anyLocation.Recognized && anyLocation.ModsDirectory == arbitraryMods &&
        anyLocation.ProfilesDirectory == arbitraryProfiles &&
        anyLocation.OverwriteDirectory == arbitraryOverwrite,
        "MO2 honors configured absolute arbitrary Mods/Profiles/Overwrite directories");
    Require(anyLocation.SelectedModlistPath("Random Profile") ==
        Path.Combine(arbitraryProfiles, "Random Profile", "modlist.txt"),
        "modlist auto-discovered on arbitrary external storage without a file picker");
    var anywhere = Mo2SourceInspector.Resolve(emptyPhysicalGame, anyLocation, "Random Profile");
    Require(anywhere.Ready && anywhere.RedscriptFiles == 1 &&
        RedscriptModCounter.CountEffective(anywhere) == 1,
        "MO2 source scan works without a direct installation from arbitrary paths");

    var unmanaged = Mo2SourceInspector.Discover(Path.Combine(root, "nonexistent-MO2"));
    Require(!unmanaged.Recognized, "missing MO2 instance is refused");


    // MO2 installation detection: portable INI or instance under LocalAppData.
    // A directory's mere existence is never enough to select an active profile.
    var mo2ExecutableDir = Path.Combine(root, "MO2 installed somewhere");
    Directory.CreateDirectory(mo2ExecutableDir);
    File.WriteAllText(Path.Combine(mo2ExecutableDir, "ModOrganizer.exe"), "fixture");
    var exampleAppData = Path.Combine(root, "UserProfile", "AppData", "Local");
    var instanceStore = Path.Combine(exampleAppData, "ModOrganizer");
    Require(!Mo2InstallLocator.Inspect("", localAppData: exampleAppData).HasConfiguration,
        "no MO2 selection never claims configured instance");
    Require(!Mo2InstallLocator.Inspect(mo2ExecutableDir,
        localAppData: exampleAppData).HasConfiguration,
        "MO2 executable alone cannot infer missing instance configuration");

    var firstInstance = Path.Combine(instanceStore, "Cyberpunk 2077");
    var secondInstance = Path.Combine(instanceStore, "Other Game");
    Directory.CreateDirectory(firstInstance);
    File.WriteAllText(Path.Combine(firstInstance, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + mo2Base.Replace('\\', '/') +
        "\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\n" +
        "[General]\nselected_profile=Active\n");
    var singleInstance = Mo2InstallLocator.Inspect(mo2ExecutableDir,
        localAppData: exampleAppData);
    Require(singleInstance.HasConfiguration && !singleInstance.IsPortable &&
        singleInstance.InstanceFolder == firstInstance,
        "one global MO2 instance is selected from LocalAppData");

    var preferred = Mo2SourceInspector.Discover(firstInstance);
    Require(preferred.PreferredProfile == "Active" && preferred.Profiles.Contains("Active"),
        "MO2 preferred profile is read from selected_profile rather than guessed from folder name");

    Directory.CreateDirectory(secondInstance);
    File.WriteAllText(Path.Combine(secondInstance, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + mo2Base.Replace('\\', '/') +
        "\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\n");
    var ambiguous = Mo2InstallLocator.Inspect(mo2ExecutableDir, localAppData: exampleAppData);
    Require(!ambiguous.HasConfiguration && ambiguous.InstanceChoices.Count == 2,
        "multiple MO2 instances require explicit instance selection; neither is assumed active");
    var chosen = Mo2InstallLocator.Inspect(mo2ExecutableDir, firstInstance, exampleAppData);
    Require(chosen.HasConfiguration && chosen.InstanceFolder == firstInstance,
        "user-selected instance resolves its own configured directories");

    var portable = Path.Combine(root, "Portable MO2");
    Directory.CreateDirectory(portable);
    File.WriteAllText(Path.Combine(portable, "ModOrganizer.exe"), "fixture");
    File.WriteAllText(Path.Combine(portable, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + mo2Base.Replace('\\', '/') +
        "\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\n" +
        "[General]\nselected_profile=Active\n");
    var detectedPortable = Mo2InstallLocator.Inspect(portable, localAppData: exampleAppData);
    Require(detectedPortable.IsPortable && detectedPortable.HasConfiguration &&
        detectedPortable.InstanceFolder == portable &&
        Mo2SourceInspector.Discover(detectedPortable.InstanceFolder).PreferredProfile == "Active",
        "portable MO2 resolves INI and preferred profile within installation folder");
    Require(Mo2SourceInspector.Discover(detectedPortable.InstanceFolder)
            .SelectedModlistPath("Active") == Path.Combine(activeProfile, "modlist.txt"),
        "portable MO2 finds active profile modlist from the same selected INI");

    var manualInstance = Path.Combine(root, "Manual instance on another drive");
    Directory.CreateDirectory(manualInstance);
    File.WriteAllText(Path.Combine(manualInstance, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + mo2Base.Replace('\\', '/') +
        "\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\n");
    var manual = Mo2InstallLocator.Inspect(mo2ExecutableDir, manualInstance, exampleAppData);
    Require(!manual.HasConfiguration && manual.InstanceFolder is null &&
        !manual.InstanceChoices.Contains(manualInstance) && manual.Detail.Contains("Select a listed instance"),
        "nonstandard global INI must not advertise an instance VERIFY cannot launch");

    // A missing configured Mods directory requires an explicit replacement and
    // validated enabled package names; arbitrary unowned files never grant checks.
    var brokenConfig = Path.Combine(root, "Broken MO2 instance");
    Directory.CreateDirectory(brokenConfig);
    File.WriteAllText(Path.Combine(brokenConfig, "ModOrganizer.ini"),
        "[Settings]\nbase_directory=" + mo2Base.Replace('\\', '/') +
        "\nmod_directory=" + Path.Combine(root, "not-real").Replace('\\', '/') +
        "\nprofiles_directory=%BASE_DIR%/profiles\n");
    var missingConfiguredMods = Mo2SourceInspector.Discover(brokenConfig);
    Require(missingConfiguredMods.Recognized && !Directory.Exists(missingConfiguredMods.ModsDirectory),
        "missing Mods directory retains configured profile discovery but cannot verify enabled packages");
    var missingConfiguredStack = Mo2SourceInspector.Resolve(emptyPhysicalGame,
        missingConfiguredMods, "Active");
    Require(missingConfiguredStack.Ready && missingConfiguredStack.GameOnlyFallback &&
        !missingConfiguredStack.ProfileVerified,
        "missing configured Mods directory excludes MO2 layers but preserves the physical game");
    var recovered = Mo2SourceInspector.Discover(brokenConfig, mo2Mods);
    Require(recovered.Recognized && recovered.ModsDirectory == mo2Mods,
        "manual Mods folder override restores INI/profile-based source resolution");

    // CET ASI coverage must come from a physical game file or enabled package,
    // not from disabled or inactive packages.
    var asiInEnabled = Path.Combine(mo2Mods, "High", "bin", "x64", "plugins",
        "cyber_engine_tweaks.asi");
    Directory.CreateDirectory(Path.GetDirectoryName(asiInEnabled)!);
    File.WriteAllText(asiInEnabled, "enabled ASI");
    var profileAsi = Mo2SourceInspector.Resolve(emptyPhysicalGame, recovered, "Active");
    Require(profileAsi.Ready && profileAsi.HasCetAsi &&
        profileAsi.CetOwners > 0 && profileAsi.HasRedscript,
        "enabled active-profile ASI/CET/REDscript resolved from winning physical files");

    var brokenList = Path.Combine(mo2Base, "profiles", "Active", "modlist.txt");
    var previousList = File.ReadAllText(brokenList);
    try
    {
        File.WriteAllText(brokenList, "+Missing Enabled Package\n" + previousList);
        var missingEnabled = Mo2SourceInspector.Resolve(emptyPhysicalGame, recovered, "Active");
        Require(missingEnabled.Ready && missingEnabled.GameOnlyFallback &&
            !missingEnabled.ProfileVerified && missingEnabled.EffectiveFiles.Values.All(f => !f.FromMo2),
            "missing enabled package excludes all MO2 packages while preserving physical-game source");
    }
    finally { File.WriteAllText(brokenList, previousList); }

    var noGame = Mo2SourceInspector.Resolve(null, recovered, "Active");
    Require(!noGame.Ready && noGame.CetOwners == 0,
        "without verified game root, a matching MO2 profile cannot claim active checks");

    var portableBase = Path.Combine(root, "Portable Optimizer Package");
    var portableApp = Path.Combine(portableBase, "app");
    Directory.CreateDirectory(portableApp);
    File.WriteAllText(Path.Combine(portableApp, PortablePackagePaths.ManagedExecutableName), "fixture");
    Require(PortablePackagePaths.RootFromAppDirectory(portableApp) == portableBase,
        "CET-style portable layout resolves package root from nested managed app");
    File.Delete(Path.Combine(portableApp, PortablePackagePaths.ManagedExecutableName));
    Require(PortablePackagePaths.RootFromAppDirectory(portableApp) == portableBase,
        "package-root detection cannot fail because the private EXE is missing or locked");
    File.WriteAllText(Path.Combine(portableApp, PortablePackagePaths.ManagedExecutableName), "fixture");
    var unrelatedBase = Path.Combine(root, "Wrong Working Folder", "app");
    Require(PortablePackagePaths.RootFromExecutablePath(
            Path.Combine(portableApp, PortablePackagePaths.ManagedExecutableName), unrelatedBase) == portableBase,
        "real managed process path wins over unrelated base-directory or working-directory hints");
    Require(PortablePackagePaths.RootFromExecutablePath(null, portableApp) == portableBase,
        "process-path unavailable falls back to the private app directory");
    Require(!Mo2FeatureGate.Enabled,
        "MO2 disabled setting cannot affect component package-root resolution");
    Require(PortablePackagePaths.RootFromAppDirectory(root) == Path.GetFullPath(root),
        "IDE/nonportable debug layout keeps its original package path");
    var exe = BackendLocator.Executable(Path.Combine(root, "app"), BackendKind.Cet);
    Require(exe.EndsWith(Path.Combine("components", "cet", "G-CET-Runtime-Profiler.exe"), StringComparison.Ordinal),
        "standalone adapter layout predictable");
    var status = await new BackendStatusRunner().ReadAsync(exe, root, BackendKind.Cet, CancellationToken.None);
    Require(!status.Responded, "missing launcher does not claim installed");
}
finally
{
    try { Directory.Delete(root, true); } catch { }
}
if (args.Length > 0)
{
    Require(args.Length == 1, "exactly one packaged GCO directory supplied");
    var delivered = Path.GetFullPath(args[0]);
    Require(Directory.Exists(delivered), "finished GCO package directory exists");
    ControllerPayloadContract.Run(delivered);
    Require(PortablePackagePaths.RootFromAppDirectory(Path.Combine(delivered, "app")) == delivered,
        "actual packaged managed app resolves root shared with native launcher and components");
    Require(PortablePackagePaths.RootFromExecutablePath(
            Path.Combine(delivered, "app", PortablePackagePaths.ManagedExecutableName),
            Path.Combine(delivered, "unrelated")) == delivered,
        "real delivered executable selects correct manifest root despite unrelated host-directory hint");
    Require(PortablePackagePaths.RootLauncherName == "Gs-Cyberpunk2077_Optimizer_v2.31.exe" &&
        File.Exists(Path.Combine(delivered, PortablePackagePaths.RootLauncherName)),
        "final GCO package includes correctly named public native launcher");
    Require(Path.GetFileName(delivered) == "G's Cyberpunk 2077 Optimization for v2.31",
        "artifact app directory uses the requested user-facing folder name");
    var releaseDirectory = Directory.GetParent(delivered)!.FullName;
    var guidePath = Path.Combine(releaseDirectory, "GCO-INSTRUCTIONS.pdf");
    Require(File.Exists(guidePath) &&
        !File.Exists(Path.Combine(delivered, "GCO-INSTRUCTIONS.pdf")) &&
        !Directory.EnumerateFiles(releaseDirectory, "*", SearchOption.AllDirectories)
            .Any(path => string.Equals(Path.GetFileName(path), "START-HERE.txt", StringComparison.OrdinalIgnoreCase)),
        "original PDF instructions ship alongside the portable app folder without legacy TXT");
    var guideBytes = File.ReadAllBytes(guidePath);
    var sourceGuide = Path.Combine(Directory.GetCurrentDirectory(), "docs", "GCO-INSTRUCTIONS.pdf");
    Require(guideBytes.AsSpan().StartsWith("%PDF-"u8) &&
        File.Exists(sourceGuide) &&
        System.Security.Cryptography.SHA256.HashData(guideBytes).AsSpan().SequenceEqual(
            System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(sourceGuide))),
        "packaged instructions are byte-identical to the source PDF");
    // Required runtime asset paths must be present and valid PNG files.
    // The builder verifies source/package identity; appearance and sizes
    // are intentionally not acceptance criteria.
    foreach (var relative in new[]
    {
        "elements/GCO_Border_Regular_1280x760_FINAL.png",
        "elements/Logo_GCO_Official.png",
        "images/V_background_1_color.png",
        "images/V_background_1_black.png",
        "images/The overflow.png",
        "images/TrueHeader_GCO_page1.png"
    })
    {
        var assetPath = Path.Combine(delivered, "assets", "ui", relative);
        Require(File.Exists(assetPath), "required runtime artwork present: " + relative);
        var bytes = File.ReadAllBytes(assetPath);
        byte[] signature = [137, 80, 78, 71, 13, 10, 26, 10];
        Require(bytes.Length >= 26 && bytes.AsSpan(0, 8).SequenceEqual(signature),
            "packaged artwork has valid PNG signature: " + relative);
    }
    Require(!Directory.Exists(Path.Combine(delivered, "components", "redscript-compiler")) &&
        !Directory.EnumerateFiles(delivered, "scc_lib.dll", SearchOption.AllDirectories).Any(),
        "third-party SCC compiler is CI-only and excluded from distributed GCO application");
    var frameworkManifest = Path.Combine(delivered, "components",
        "redruntime", "source-sha256.json");
    Require(File.Exists(frameworkManifest),
        "framework owner source hash manifest is shipped outside the game overlay");
    using (var nativeSources = System.Text.Json.JsonDocument.Parse(
               File.ReadAllText(frameworkManifest)))
    {
        var entries = nativeSources.RootElement.EnumerateArray().ToArray();
        Require(entries.Length >= 11, "complete deployable owner REDruntime source inventory");
        foreach (var item in entries)
        {
            var relative = item.GetProperty("path").GetString()!;
            Require(relative.StartsWith("r6/scripts/G-RedRuntime/",
                        StringComparison.OrdinalIgnoreCase) &&
                    !relative.Contains("optional-native", StringComparison.OrdinalIgnoreCase),
                "experimental REDscript native backend cannot ship in GCO package");
            var installed = Path.Combine(delivered, "components", "redruntime", "owner",
                relative.Replace('/', Path.DirectorySeparatorChar));
            Require(File.Exists(installed) &&
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    File.ReadAllBytes(installed))).Equals(
                        item.GetProperty("sha256").GetString(),
                        StringComparison.OrdinalIgnoreCase),
                "packaged framework source retains owner SHA: " + relative);
        }
    }
    Require(!Directory.Exists(Path.Combine(delivered, "components",
                 "redruntime", "owner", "optional-native")),
        "inactive native-location backend must be absent from published GCO artifacts");
    var verification = ComponentBundleVerifier.Inspect(delivered);
    Require(verification.Ready,
        "finished CI package contains both profiler managers and all required verified payloads: " +
        verification.Detail);
}
Console.WriteLine($"PASS {checks} installation/CLI/package contracts.");
