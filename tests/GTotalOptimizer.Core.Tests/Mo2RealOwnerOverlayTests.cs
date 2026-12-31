using GTotalOptimizer.Core;
using System.Security.Cryptography;
using System.Text.Json;

internal static class Mo2RealOwnerOverlayTests
{
    public static async Task RunAsync(string verifiedPackageRoot, string officialCetAsi,
        string? realZeroEngineDirectory = null, string scenario = "namespaced-complete")
    {
        if (!File.Exists(officialCetAsi))
            throw new FileNotFoundException("Official CET fixture binary unavailable.", officialCetAsi);
        var bundle = ComponentBundleVerifier.Inspect(verifiedPackageRoot);
        if (!bundle.Ready)
            throw new InvalidDataException("GCO_MO2_OWNER_BUNDLE_UNVERIFIED: " + bundle.Detail);
        if (bundle.Target == FrameworkTarget.Cyberpunk25)
        {
            await RunCp25CompositionAsync(verifiedPackageRoot, officialCetAsi, bundle);
            return;
        }

        var folder = Path.Combine(Path.GetTempPath(), "gco-mo2-realowner-" + Guid.NewGuid().ToString("N"));
        const string sessionId = "abcdef0123456789abcdef0123456789";
        try
        {
            string game = Path.Combine(folder, "game");
            string instance = Path.Combine(folder, "MO2-instance");
            string local = Path.Combine(folder, "local");
            string asiRel = Path.Combine("bin", "x64", "plugins", "cyber_engine_tweaks.asi");
            string asi = Path.Combine(game, asiRel);
            Directory.CreateDirectory(Path.GetDirectoryName(asi)!);
            File.Copy(officialCetAsi, asi);
            var sourceSha = Sha256(asi);
            Directory.CreateDirectory(Path.Combine(game, "red4ext", "plugins"));
            File.WriteAllBytes(Path.Combine(game, "bin", "x64", "Cyberpunk2077.exe"), []);

            void Put(string relative, string value)
            {
                string target = Path.Combine(instance, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllText(target, value);
            }
            Put("ModOrganizer.ini", "[Settings]\nbase_directory=.\nselected_profile=Heavy\n");
            Put("profiles/Heavy/modlist.txt", "+SimpleCETMod\n");
            Put("profiles/Other/modlist.txt", "-SimpleCETMod\n");
            Put("mods/SimpleCETMod/bin/x64/plugins/cyber_engine_tweaks/mods/Example/init.lua",
                "registerForEvent('onInit', function() end)\n");
            // Optional private *historical real source* fixture. Never commit
            // or upload these files; CI checks them out read-only in RUNNER_TEMP.
            string? sourceZeroHash = null;
            if (scenario is not ("namespaced-complete" or "namespaced-worker-missing" or
                                 "original-adaptive" or "legacy-integrated" or "legacy-worker-missing"))
                throw new InvalidDataException("MO2_UNKNOWN_REAL_OWNER_TEST_SCENARIO");
            if (scenario != "namespaced-complete" && string.IsNullOrWhiteSpace(realZeroEngineDirectory))
                throw new InvalidDataException("MO2_VARIANT_0ENGINE_REQUIRES_REAL_SOURCE");
            if (!string.IsNullOrWhiteSpace(realZeroEngineDirectory))
            {
                var source = Path.GetFullPath(realZeroEngineDirectory);
                var sourceInit = Path.Combine(source, "init.lua");
                if (!File.Exists(sourceInit))
                    throw new InvalidDataException("MO2_REAL_0ENGINE_SOURCE_INIT_MISSING");
                sourceZeroHash = Sha256(sourceInit);
                var destination = Path.Combine(instance, "mods", "SimpleCETMod", "bin", "x64",
                    "plugins", "cyber_engine_tweaks", "mods", "0-Engine");
                int files = 0;
                foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("MO2_REAL_0ENGINE_FIXTURE_LINKED_INPUT_REFUSED");
                    if (++files > 5000)
                        throw new InvalidDataException("MO2_REAL_0ENGINE_FIXTURE_OVERSIZED");
                    var relative = Path.GetRelativePath(source, file);
                    var normalized = relative.Replace('\\', '/');
                    if ((scenario == "namespaced-worker-missing" &&
                         normalized.Equals("modules/G-CET/Scheduler.lua",
                             StringComparison.OrdinalIgnoreCase)) ||
                        (scenario == "legacy-worker-missing" &&
                         normalized.Equals("modules/Scheduler.lua",
                             StringComparison.OrdinalIgnoreCase)))
                        continue; // Simulate missing worker, preserving exact host init.
                    var target = Path.Combine(destination, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target);
                    if (Sha256(file) != Sha256(target))
                        throw new InvalidDataException("MO2_REAL_0ENGINE_INPUT_PROJECTION_MISMATCH");
                }
            }
            // Reinstall following a completed MO2 capture: Overwrite is
            // evidence, not a live GRSP manager installation footprint.
            const string prior = "red4ext/plugins/G-REDscript-Profiler/RESULTS/Capture_0001_WORLD_123/GRSP_Summary.csv";
            const string priorStatus = "red4ext/plugins/G-REDscript-Profiler/RESULTS/GRSP_Status.txt";
            Put("overwrite/" + prior, "previous,completed,capture");
            Put("overwrite/" + priorStatus, "previous status");
            // Reproduce a second installation after a previous MO2 capture:
            // runtime sidecars remain in Overwrite, but no controls source.
            const string controlsLog = "bin/x64/plugins/cyber_engine_tweaks/mods/CETProfilerControls/CETProfilerControls.log";
            const string controlsDb = "bin/x64/plugins/cyber_engine_tweaks/mods/CETProfilerControls/db.sqlite3";
            const string exampleLog = "bin/x64/plugins/cyber_engine_tweaks/mods/Example/Example.log";
            const string exampleDb = "bin/x64/plugins/cyber_engine_tweaks/mods/Example/db.sqlite3";
            foreach (var residue in new[] { controlsLog, controlsDb, exampleLog, exampleDb })
                Put("overwrite/" + residue, "previous runtime state");
            var details = Mo2SourceInspector.Discover(instance);
            var effective = Mo2SourceInspector.Resolve(game, details, "Heavy");
            var expectedCetOwners = string.IsNullOrWhiteSpace(realZeroEngineDirectory) ? 1 : 2;
            if (!effective.Ready || !effective.ProfileVerified || effective.GameOnlyFallback ||
                !effective.HasCetAsi || effective.CetOwners != expectedCetOwners)
                throw new InvalidDataException("MO2_REAL_OWNER_SELECTED_PROFILE_NOT_ADMITTED");

            if (!string.IsNullOrWhiteSpace(realZeroEngineDirectory) &&
                !effective.HasZeroEngine)
                throw new InvalidDataException("MO2_REAL_0ENGINE_EFFECTIVE_WINNER_NOT_ADMITTED");
            var output = await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(
                verifiedPackageRoot, game, effective, sessionId, localAppData: local);
            var names = output.Files.Select(x => x.GameRelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            const string init = "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/init.lua";
            const string namespaced = "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/modules/G-CET/Scheduler.lua";
            const string rootScheduler = "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/modules/Scheduler.lua";
            const string adaptiveScheduler = "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine/modules/CETProfilerScheduler.lua";
            // These are source-owner postconditions, not replacement Lua
            // implementation: only the recognized current state may change.
            if (realZeroEngineDirectory is not null)
            {
                bool ownsInit = names.Contains(init);
                bool ownsRoot = names.Contains(rootScheduler);
                bool ownsAdaptive = names.Contains(adaptiveScheduler);
                bool ownsNamespaced = names.Contains(namespaced);
                bool good = scenario switch
                {
                    "namespaced-complete" => !ownsInit && !ownsRoot && !ownsAdaptive && !ownsNamespaced,
                    "namespaced-worker-missing" => !ownsInit && !ownsRoot && !ownsAdaptive && ownsNamespaced,
                    "original-adaptive" => ownsInit && !ownsRoot && ownsAdaptive && !ownsNamespaced,
                    "legacy-integrated" => !ownsInit && !ownsRoot && !ownsAdaptive && !ownsNamespaced,
                    "legacy-worker-missing" => !ownsInit && ownsRoot && !ownsAdaptive && !ownsNamespaced,
                    _ => false
                };
                if (!good)
                    throw new InvalidDataException(
                        "MO2_REAL_OWNER_WORKER_POSTCONDITION_FAILED: scenario=" + scenario +
                        " init=" + ownsInit + " root=" + ownsRoot +
                        " adaptive=" + ownsAdaptive + " namespaced=" + ownsNamespaced);
            }
            if (!names.Contains("bin/x64/plugins/cyber_engine_tweaks.asi") ||
                !names.Contains("red4ext/plugins/G-REDscript-Profiler.dll") ||
                !names.Contains("bin/x64/plugins/cyber_engine_tweaks/mods/CETProfilerControls/init.lua"))
                throw new InvalidDataException("MO2_REAL_OWNER_PROFILER_PAYLOAD_INCOMPLETE");

            foreach (var item in output.Files)
            {
                var full = Path.Combine(output.StagingDirectory,
                    item.GameRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full) || Sha256(full) != item.Sha256 ||
                    new FileInfo(full).Length != item.Size)
                    throw new InvalidDataException("MO2_REAL_OWNER_STAGED_OUTPUT_HASH_MISMATCH");
            }
            if (Sha256(asi) != sourceSha ||
                File.Exists(Path.Combine(game, "red4ext", "plugins", "G-REDscript-Profiler.dll")) ||
                Directory.Exists(Path.Combine(game, "bin", "x64", "plugins",
                    ".cet_runtime_profiler")) ||
                Directory.Exists(Path.Combine(game, "bin", "x64", "plugins",
                    "cyber_engine_tweaks", "mods", "CETProfilerControls")))
                throw new InvalidDataException("MO2_REAL_OWNER_CHANGED_LIVE_GAME");

            using var json = JsonDocument.Parse(File.ReadAllText(output.JournalFile));
            if (json.RootElement.GetProperty("phase").GetString() != "prepared")
                throw new InvalidDataException("MO2_REAL_OWNER_SESSION_NOT_JOURNALED");
            if (json.RootElement.TryGetProperty("priorGrspResultsRoot", out _))
                throw new InvalidDataException("MO2_REAL_OWNER_INSTALL_ARCHIVED_UNCOLLECTED_RESULTS");
            foreach (var relative in new[] { prior, priorStatus })
            {
                var original = Path.Combine(instance, "overwrite", relative);
                if (!File.Exists(original) ||
                    File.Exists(Path.Combine(output.StagingDirectory, relative)))
                    throw new InvalidDataException("MO2_REAL_OWNER_INSTALL_CHANGED_LIVE_OUTPUT");
            }
            Mo2ProfilerOverlayBuilder.VerifyPrepared(output, effective);
            foreach (var residue in new[] { controlsLog, controlsDb, exampleLog, exampleDb })
            {
                if (File.ReadAllText(Path.Combine(instance, "overwrite", residue)) != "previous runtime state" ||
                    names.Contains(residue) ||
                    json.RootElement.GetProperty("originalSources").TryGetProperty(residue, out _))
                    throw new InvalidDataException("MO2_CET_RUNTIME_SIDECAR_TREATED_AS_SOURCE: " + residue);
            }
            // Runtime state can change without changing executable sources.
            // Keep the real owner archive, restore and Page 2 checks active.
            foreach (var residue in new[] { controlsLog, controlsDb, exampleLog, exampleDb })
                Put("overwrite/" + residue, "updated runtime state");
            Mo2ProfilerOverlayBuilder.VerifyPrepared(output,
                Mo2SourceInspector.Resolve(game, details, "Heavy"));
            if (realZeroEngineDirectory is null)
            {
                const string unknown = "red4ext/plugins/G-REDscript-Profiler/foreign-config.json";
                Put("overwrite/" + unknown, "foreign configuration");
                var foreign = Mo2SourceInspector.Resolve(game, details, "Heavy");
                try
                {
                    await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(
                        verifiedPackageRoot, game, foreign, "fedcba9876543210fedcba9876543210",
                        localAppData: local);
                    throw new Exception("MO2_REAL_GRSP_FOREIGN_INSTALL_DATA_ACCEPTED");
                }
                catch (InvalidOperationException ex) when (
                    ex.Message.Contains("Authoritative GRSP owner refused", StringComparison.Ordinal))
                {
                    if (File.ReadAllText(Path.Combine(instance, "overwrite", unknown)) != "foreign configuration" ||
                        File.ReadAllText(Path.Combine(instance, "overwrite", prior)) != "previous,completed,capture")
                        throw new InvalidDataException("MO2_REAL_GRSP_REFUSAL_MODIFIED_ORIGINAL");
                    Console.WriteLine("PASS real GRSP owner still refuses foreign non-result data");
                }
            }
            Mo2ProfilerOverlayBuilder.DiscardBeforeStart(output);
            if (File.Exists(Path.Combine(instance, "overwrite", prior)) ||
                File.Exists(Path.Combine(instance, "overwrite", priorStatus)) ||
                Directory.Exists(Path.Combine(local, "GCO", "MO2Bridge", "recovery", sessionId, "prior-grsp-results")))
                throw new InvalidDataException("MO2_REAL_OWNER_START_FAILED_TO_DISCARD_OLD_OUTPUT");
            if (!string.IsNullOrWhiteSpace(realZeroEngineDirectory) &&
                (Sha256(Path.Combine(realZeroEngineDirectory, "init.lua")) != sourceZeroHash ||
                !File.Exists(Path.Combine(instance, "mods", "SimpleCETMod", "bin", "x64",
                    "plugins", "cyber_engine_tweaks", "mods", "0-Engine", "init.lua"))))
                throw new InvalidDataException("MO2_REAL_0ENGINE_HISTORICAL_SOURCE_CHANGED");
            if (realZeroEngineDirectory is null)
            {
                // Only this disposable test created the foreign refusal file.
                File.Delete(Path.Combine(instance, "overwrite", "red4ext", "plugins",
                    "G-REDscript-Profiler", "foreign-config.json"));
                await Mo2RealCollectionTests.RunAsync(verifiedPackageRoot, game, instance, local, output);
            }
            else if (scenario == "namespaced-complete")
            {
                await Mo2RealCollectionTests.RunAsync(verifiedPackageRoot, game, instance, local,
                    output, verifyPage2: true);
            }
            foreach (var residue in new[] { controlsLog, controlsDb, exampleLog, exampleDb })
                if (File.ReadAllText(Path.Combine(instance, "overwrite", residue)) != "updated runtime state")
                    throw new InvalidDataException("MO2_CET_RUNTIME_SIDECAR_NOT_PRESERVED: " + residue);
            Console.WriteLine("PASS real CET owner accepts and preserves residual controls log/database and mod runtime state");
            if (realZeroEngineDirectory is null)
            {
                // Additive real-owner proof of the physical native deployment.
                // The original virtual-overlay and collection contracts above
                // remain unchanged. This uses actual owner-produced ASI bytes
                // and the actual CET manager's original backup.
                var physicalLocal = Path.Combine(folder, "physical-native-local");
                var fresh = Mo2SourceInspector.Resolve(game, details, "Heavy");
                var physical = await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(
                    verifiedPackageRoot, game, fresh, Guid.NewGuid().ToString("N"), localAppData: physicalLocal);
                var expectedNative = physical.Files.Single(f =>
                    f.GameRelativePath.Equals(Mo2ProfilerOverlayBuilder.CetAsiRelative, StringComparison.OrdinalIgnoreCase));
                Mo2ProfilerOverlayBuilder.VerifyPrepared(physical, fresh);
                Mo2ProfilerOverlayBuilder.ActivatePhysicalCetForLaunch(physical, fresh);
                if (Sha256(asi) != expectedNative.Sha256 ||
                    File.Exists(Path.Combine(physical.StagingDirectory, Mo2ProfilerOverlayBuilder.CetAsiRelative)) ||
                    !File.Exists(Path.Combine(physical.StagingDirectory, "red4ext", "plugins", "G-REDscript-Profiler.dll")))
                    throw new InvalidDataException("MO2_REAL_PHYSICAL_CET_NATIVE_DEPLOYMENT_FAILED");
                if (Mo2ProfilerOverlayBuilder.RestoreOutstandingSessions(physicalLocal, () => { }) != 1 ||
                    Sha256(asi) != sourceSha)
                    throw new InvalidDataException("MO2_REAL_PHYSICAL_CET_NATIVE_RESTORE_FAILED");
                Console.WriteLine("PASS real owner physical CET ASI exact deployment and restore; GRSP remains virtual");
            }
            Console.WriteLine("PASS Stage 3 REAL CET + GRSP owner install on disposable " +
                (realZeroEngineDirectory is null ? "original no-0-Engine" :
                    "historical 0-Engine " + scenario) +
                " profile fixture: " + output.Files.Count +
                " verified virtual overlay files; game and mod originals unchanged");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }


    // Exercise the existing actual owners and projection machinery below the
    // real-game admission boundary. No fake game identity or bypass in
    // product code: the public Direct/MO2 entry points MUST refuse this stub.
    private static async Task RunCp25CompositionAsync(string package, string official, VerifiedBundle bundle)
    {
        var root = Path.Combine(Path.GetTempPath(), "gco-cp25-owner-composition-" + Guid.NewGuid().ToString("N"));
        var game = Path.Combine(root, "game");
        var instance = Path.Combine(root, "MO2");
        var local = Path.Combine(root, "local");
        const string asi = "bin/x64/plugins/cyber_engine_tweaks.asi";
        const string redDll = "red4ext/plugins/G-REDscript-Profiler.dll";
        const string redResults = "red4ext/plugins/G-REDscript-Profiler/RESULTS/Capture_0001_REPLAY_1000";
        const string ownerState = "red4ext/plugins/G-REDscript-Profiler/.manager_state.json";
        const string marker = Mo2ProfilerOverlayBuilder.Cp25AdmissionMarker;
        const string markerText = "I_ACCEPT_UNVERIFIED_CP25_ABI";
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("CP25_OWNER_COMPOSITION: " + detail);
        }
        static void Put(string root, string relative, string value)
        {
            var target = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, value);
        }
        var commands = new ComponentCommandRunner();
        async Task<ComponentCommandResult> Run(BackendKind kind, string command, string ownerGame,
            string? results = null)
        {
            var exe = kind == BackendKind.Cet ? bundle.CetExecutable! : bundle.GrspExecutable!;
            var result = await commands.RunAsync(kind, exe, command, ownerGame,
                CancellationToken.None, resultsRoot: results);
            Check(result.Ok, kind + " " + command + ": " + result.Detail);
            return result;
        }
        async Task InstallOwners(string fixture)
        {
            await Run(BackendKind.Cet, "install", fixture);
            await Run(BackendKind.Grsp, "install", fixture);
        }
        async Task CollectOwners(string fixture, string captureRoot, string label)
        {
            var workflow = new UnifiedProfilerWorkflow(package, local);
            var ready = await workflow.InspectAsync(fixture);
            Check(ready.BothCaptured, label + " both owner F11 gates: " + ready);
            foreach (var kind in new[] { BackendKind.Cet, BackendKind.Grsp })
            {
                var collected = await Run(kind, "collect", fixture, Path.Combine(captureRoot, kind.ToString()));
                Check(collected.ArchivePath is { } path && Directory.Exists(path) &&
                    Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any(),
                    label + " missing actual owner archive " + kind);
            }
        }
        try
        {
            Put(game, "bin/x64/Cyberpunk2077.exe", "INERT NEVER LAUNCH");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(game, asi))!);
            File.Copy(official, Path.Combine(game, asi));
            Directory.CreateDirectory(Path.Combine(game, "red4ext/plugins"));
            var original = Sha256(Path.Combine(game, asi));
            Check(original.Equals(FrameworkPreflight.Cp25CetSha256, StringComparison.OrdinalIgnoreCase),
                "wrong official CET");
            var workflow = new UnifiedProfilerWorkflow(package, local);
            var refused = await workflow.InstallAsync(game);
            Check(!refused.Ok && refused.Detail.Contains("executable identity") &&
                !workflow.HasRecoveryJournal && Sha256(Path.Combine(game, asi)) == original &&
                !File.Exists(Path.Combine(game, redDll)), "public Direct identity gate changed");

            // Actual Direct owner composition, never claim a valid game session.
            await InstallOwners(game);
            var installed = await workflow.InspectAsync(game);
            Check(installed.BothInstalled && File.ReadAllText(Path.Combine(game, marker)) == markerText,
                "combined Direct owner readiness");
            var directRed = Path.Combine(game, redResults);
            var directWritten = Mo2RealCollectionTests.ReplayRecordedNativeOutput(package, game, directRed);
            var before = await workflow.InspectAsync(game);
            Check(before.CetCaptureReady && !before.GrspCaptureReady, "Direct incomplete F11 gate");
            File.WriteAllText(Path.Combine(directRed, "GCO-F11-Complete.flag"), "F11_STOP");
            await CollectOwners(game, Path.Combine(root, "direct-archives"), "Direct");
            await Run(BackendKind.Grsp, "restore", game);
            await Run(BackendKind.Cet, "restore", game);
            Check(Sha256(Path.Combine(game, asi)) == original && !File.Exists(Path.Combine(game, redDll)) &&
                !File.Exists(Path.Combine(game, marker)) && !File.Exists(Path.Combine(game, ownerState)),
                "Direct original-byte restore");
            Check(!directWritten.Any(File.Exists), "Direct collected owner output remains live");
            Console.WriteLine("PASS CP2.5 actual Direct owner composition, strict F11, collection, restore; public inert-game refusal");

            // Simulate an already admitted recording below the inert-game identity gate.
            var closePackage = Path.Combine(root, "close");
            Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(package, closePackage);
            foreach (var complete in new[] { true, false })
            {
                await InstallOwners(game);
                var closeId = Guid.NewGuid().ToString("N");
                CollectedCaptureStore.CreateDatedSessionFolder(closePackage, closeId,
                    DateTimeOffset.Now.AddMinutes(complete ? -1 : 0), game);
                var closeJournal = Path.Combine(closePackage, "RESULTS", "GCO-active-profile-session.json");
                File.WriteAllText(closeJournal, JsonSerializer.Serialize(new
                {
                    gameRoot = game, sessionId = closeId, stage = "capture-attempt",
                    targetGame = "2.5", packageManifestSha256 = bundle.ManifestSha256
                }));
                if (complete)
                {
                    Mo2RealCollectionTests.ReplayRecordedNativeOutput(package, game, directRed);
                    File.WriteAllText(Path.Combine(directRed, "GCO-F11-Complete.flag"), "F11_STOP");
                }
                var closing = new UnifiedProfilerWorkflow(closePackage, local);
                var restored = await closing.PreserveAndRestoreOnCloseAsync(game);
                Check(restored.Ok && Sha256(Path.Combine(game, asi)) == original &&
                    !File.Exists(Path.Combine(game, redDll)), "shutdown restore: " + restored.Detail);
                var reopened = new UnifiedProfilerWorkflow(closePackage, local);
                if (complete)
                {
                    Check(reopened.ReadCollected(game, true) is { Cet: not null, Redscript: not null,
                        CollectionAttempted: false }, "shutdown lost mandatory pair");
                    reopened.RecordCollectInvoked(game);
                    var collected = await reopened.CollectResultsAsync(game);
                    Check(collected.Ok, "collection after shutdown: " + collected.Detail);
                    reopened.RecordCollectionAttempt(game, true);
                }
                else Check(!(await reopened.CollectResultsAsync(game)).Ok, "empty recording admitted");
            }
            Console.WriteLine("PASS Direct shutdown with complete and empty recordings, reopen and collect");

            Put(instance, "ModOrganizer.ini", "[Settings]\nbase_directory=.\nselected_profile=Heavy\n");
            Put(instance, "profiles/Heavy/modlist.txt", "+Example\n");
            Put(instance, "mods/Example/bin/x64/plugins/cyber_engine_tweaks/mods/Example/init.lua",
                "registerForEvent('onInit', function() end)\n");
            var details = Mo2SourceInspector.Discover(instance);
            var stack = Mo2SourceInspector.Resolve(game, details, "Heavy");
            Check(stack.Ready && stack.ProfileVerified && stack.HasCetAsi, "MO2 source fixture");
            string id = Guid.NewGuid().ToString("N");
            try
            {
                await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(package, game, stack, id,
                    localAppData: local);
                throw new Exception("CP25_PUBLIC_MO2_INERT_ADMISSION_ACCEPTED");
            }
            catch (InvalidDataException ex) when (ex.Message.Contains("executable identity")) { }
            Check(!Directory.Exists(Path.Combine(local, "GCO", "MO2Bridge", "journals")),
                "failed public MO2 admission mutated deployment");

            // Invoke the existing isolated owner projection directly, as the
            // structural fixture tests do, with the verified package identity.
            var prepared = await Mo2ProfilerOverlayBuilder.PrepareAsync(game, stack, id,
                (fixture, _) => InstallOwners(fixture), localAppData: local,
                cetResultPatterns: Mo2NativeOutputReset.ReadCetPatterns(bundle.CetExecutable!),
                packageManifestSha256: bundle.ManifestSha256);
            var stagedMarker = Path.Combine(prepared.StagingDirectory, marker);
            Check(prepared.Files.Count(f => f.GameRelativePath == marker) == 1 &&
                File.ReadAllText(stagedMarker) == markerText &&
                !File.Exists(Path.Combine(prepared.StagingDirectory, ownerState)) &&
                !File.Exists(Path.Combine(game, marker)) && Sha256(Path.Combine(game, asi)) == original,
                "MO2 exact admission marker / ownership boundary");
            Mo2ProfilerOverlayBuilder.VerifyPrepared(prepared, stack);
            File.WriteAllText(stagedMarker, "tampered");
            try
            {
                Mo2ProfilerOverlayBuilder.VerifyPrepared(prepared, stack);
                throw new Exception("CP25_MO2_TAMPERED_MARKER_ACCEPTED");
            }
            catch (InvalidDataException) { }
            File.WriteAllText(stagedMarker, markerText);
            Mo2ProfilerOverlayBuilder.VerifyPrepared(prepared, stack);
            var selection = new Mo2ProfileSelection(true, "", instance, instance, game,
                "Heavy", ["Heavy"], stack);
            try
            {
                workflow.BeginMo2CaptureAttempt(selection, prepared);
                throw new Exception("CP25_MO2_INERT_SESSION_ACCEPTED");
            }
            catch (InvalidDataException ex) when (ex.Message.Contains("executable identity")) { }
            Check(!workflow.HasRecoveryJournal, "inert MO2 attempt created capture journal");
            Mo2ProfilerOverlayBuilder.DiscardBeforeStart(prepared);
            Mo2ProfilerOverlayBuilder.ActivatePhysicalCetForLaunch(prepared, stack);
            Check(!File.Exists(Path.Combine(prepared.StagingDirectory, asi)) &&
                File.Exists(stagedMarker) && !File.Exists(Path.Combine(game, redDll)),
                "physical CET and virtual GRSP placement");
            Mo2ProfilerOverlayBuilder.RecordTestLaunchPhase(prepared, "prepared", "test-launch-pending");
            using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/d /c exit 17")
                { UseShellExecute = false, CreateNoWindow = true })!;
            child.WaitForExit();
            Check(child.ExitCode == 17, "inert process fixture");
            Mo2ProfilerOverlayBuilder.RecordTestLaunchPhase(prepared, "test-launch-pending", "test-launched", child.Id);
            var journal = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(prepared.JournalFile))!.AsObject();
            var fixtureRoot = journal["fixtureRoot"]!.GetValue<string>();
            var overwrite = stack.OverwriteDirectory!;
            var virtualRed = Path.Combine(overwrite, redResults);
            var written = Mo2RealCollectionTests.ReplayRecordedNativeOutput(package, game, virtualRed);
            Mo2NativeOutputReset.ProjectForCollection(journal, fixtureRoot);
            before = await workflow.InspectAsync(fixtureRoot);
            Check(before.CetCaptureReady && !before.GrspCaptureReady, "MO2 incomplete F11 gate");
            File.WriteAllText(Path.Combine(virtualRed, "GCO-F11-Complete.flag"), "F11_STOP");
            Mo2NativeOutputReset.ProjectForCollection(journal, fixtureRoot);
            await CollectOwners(fixtureRoot, Path.Combine(root, "mo2-archives"), "MO2");
            Mo2ProfilerOverlayBuilder.RetireCompletedTest(prepared);
            Check(!written.Any(File.Exists) && Sha256(Path.Combine(game, asi)) == original &&
                !File.Exists(Path.Combine(game, marker)) && !File.Exists(Path.Combine(game, redDll)),
                "MO2 exact original restore and output retirement");
            Console.WriteLine("PASS CP2.5 actual MO2 owner marker, projection, strict F11, physical CET restore and virtual GRSP retirement; public inert-game refusal");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }


    // Real framework bytes, disposable game root. This test never launches
    // Cyberpunk, invokes SCC, or loads a game/plugin binary.
    internal static async Task RunCp25TargetAdmissionAsync(string package, string official, string game, string scenario)
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("CP25_REAL_TARGET: " + detail);
        }
        static void Put(string root, string relative, string value)
        {
            var target = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, value);
        }
        Check(scenario is "direct" or "mo2", "unknown real-target scenario");
        var bundle = ComponentBundleVerifier.Inspect(package);
        Check(bundle.Ready && bundle.Target == FrameworkTarget.Cyberpunk25, bundle.Detail);
        var asi = Path.Combine(game, "bin/x64/plugins/cyber_engine_tweaks.asi");
        var red = Path.Combine(game, "red4ext/plugins/G-REDscript-Profiler.dll");
        var marker = Path.Combine(game, Mo2ProfilerOverlayBuilder.Cp25AdmissionMarker);
        Directory.CreateDirectory(Path.GetDirectoryName(asi)!);
        Directory.CreateDirectory(Path.GetDirectoryName(red)!);
        File.Copy(official, asi);
        var original = Sha256(asi);
        var hostRoot = Path.Combine(game, "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine");
        var hostBefore = Directory.EnumerateFiles(hostRoot, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(hostRoot, path), Sha256, StringComparer.OrdinalIgnoreCase);
        bool HostRestored() => hostBefore.Count == Directory.EnumerateFiles(hostRoot, "*", SearchOption.AllDirectories).Count() &&
            hostBefore.All(entry => File.Exists(Path.Combine(hostRoot, entry.Key)) &&
                Sha256(Path.Combine(hostRoot, entry.Key)) == entry.Value);
        var root = Path.Combine(Path.GetDirectoryName(game)!, "target-admission-" + Path.GetFileName(game));
        var instance = Path.Combine(root, "MO2");
        var local = Path.Combine(root, "local");
        var workflow = new UnifiedProfilerWorkflow(package, local);
        var image = Path.Combine(game, "bin/x64/Cyberpunk2077.exe");
        var metadata = System.Diagnostics.FileVersionInfo.GetVersionInfo(image);
        Console.WriteLine("CP2.5 fixture PE version: fixed=" +
            FormattableString.Invariant($"{metadata.FileMajorPart}.{metadata.FileMinorPart}.{metadata.FileBuildPart}.{metadata.FilePrivatePart}") +
            "; FileVersion=" + metadata.FileVersion + "; ProductVersion=" + metadata.ProductVersion +
            "; SHA-256=" + Sha256(image));
        var preflight = FrameworkPreflight.Inspect(game, FrameworkTarget.Cyberpunk25);
        Check(preflight.Ready, preflight.Detail);
        string expectedRed4 = Path.GetFileName(game).EndsWith("-1311", StringComparison.Ordinal) ? "1.31.1" : "1.31.0";
        var red4Path = Path.Combine(game, "red4ext/RED4ext.dll");
        var red4Hash = Sha256(red4Path);
        Check(preflight.Gates.Single(g => g.Name == "RED4ext") is { Ready: true } gate &&
            gate.Required == expectedRed4, "Expected actual RED4ext " + expectedRed4);
        Console.WriteLine("PASS actual RED4ext " + expectedRed4 + " (" + scenario + ") SHA256=" + red4Hash);
        Check(FrameworkPreflight.HasCp25ExecutableIdentity(game), "session executable identity disagrees with preflight");

        // Real Windows sharing failure on the exact supported executable, not
        // a guessed alternate image. Closing the handle must restore admission.
        using (var locked = new FileStream(image, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var blocked = FrameworkPreflight.Inspect(game, FrameworkTarget.Cyberpunk25);
            Check(!blocked.Ready && blocked.Detail.Contains("could not read executable SHA-256") &&
                blocked.Detail.Contains("REFRESH/VERIFY") && blocked.Gates.All(g => g.Ready),
                "Read/share failure not distinguished: " + blocked.Detail);
        }
        Check(FrameworkPreflight.Inspect(game, FrameworkTarget.Cyberpunk25).Ready, "Exact executable did not recover after releasing file handle");
        Console.WriteLine("PASS exact executable read/share refusal and automatic re-admission after handle release");

        if (scenario == "direct")
        {
            // A missing real compiler library must refuse before owner mutation.
            var library = Path.Combine(game, "engine/tools/scc_lib.dll");
            var withheld = library + ".withheld";
            File.Move(library, withheld);
            try
            {
                var refusal = await workflow.InstallAsync(game);
                Check(!refusal.Ok && !workflow.HasRecoveryJournal &&
                    Sha256(asi) == original && !File.Exists(red), "missing compiler mutated Direct");
            }
            finally { File.Move(withheld, library); }
    
            var installed = await workflow.InstallAsync(game);
            Check(installed.Ok && workflow.HasRecoveryJournal, installed.Detail);
            var state = await workflow.InspectAsync(game);
            Check(state.BothInstalled && workflow.HasInstalledFrameworkBaseline(game, state),
                "installed Direct identity or original CET baseline not verified");
            Check(File.Exists(marker), "Direct GRSP marker absent");
            var directId = workflow.BeginCaptureAttempt(game);
            Check(directId.Length == 32 && workflow.HasCaptureAttempt(game), "Direct session not bound");
            var incomplete = await workflow.CollectResultsAsync(game);
            Check(!incomplete.Ok, "Direct empty capture accepted");
            Check((await workflow.ResetNativeOutputAsync(game)).Ok &&
                workflow.AbandonCurrentUncollected(game) && !workflow.HasCaptureAttempt(game) &&
                workflow.HasInstalledFrameworkBaseline(game, await workflow.InspectAsync(game)),
                "Direct interrupted attempt did not return to installed state");
            Check(workflow.BeginCaptureAttempt(game) != directId, "Direct reset reused capture identity");
            var restored = await workflow.RestoreOwnedAsync(game);
            Check(restored.RestoreVerified && !workflow.HasRecoveryJournal &&
                Sha256(asi) == original && Sha256(red4Path) == red4Hash && !File.Exists(red) && !File.Exists(marker) && HostRestored(),
                "Direct original-byte restore: " + restored.Detail);
            Console.WriteLine("PASS CP2.5 actual framework identity, public Direct install, session binding, incomplete capture refusal and restore");
            return;
        }

        Put(instance, "ModOrganizer.ini", "[Settings]\nbase_directory=.\nselected_profile=Heavy\n");
        Put(instance, "profiles/Heavy/modlist.txt", "+Example\n");
        Put(instance, "mods/Example/bin/x64/plugins/cyber_engine_tweaks/mods/Example/init.lua",
            "registerForEvent('onInit', function() end)");
        var stack = Mo2SourceInspector.Resolve(game, Mo2SourceInspector.Discover(instance), "Heavy");
        Check(stack.Ready && stack.ProfileVerified, "MO2 source fixture");
        var effective = FrameworkPreflight.InspectMo2(game, stack, FrameworkTarget.Cyberpunk25);
        Check(effective.Ready && effective.Gates.Single(g => g.Name == "RED4ext").Required == expectedRed4, effective.Detail);
        var session = Guid.NewGuid().ToString("N");
        var prepared = await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(package, game, stack,
            session, localAppData: local);
        Mo2ProfilerOverlayBuilder.VerifyPrepared(prepared, stack);
        Check(prepared.Files.Count(f => f.GameRelativePath == Mo2ProfilerOverlayBuilder.Cp25AdmissionMarker) == 1 &&
            !File.Exists(marker) && !File.Exists(red) && Sha256(asi) == original,
            "MO2 prepared owner placement");
        var selection = new Mo2ProfileSelection(true, "", instance, instance, game,
            "Heavy", ["Heavy"], stack);
        workflow.BeginMo2CaptureAttempt(selection, prepared);
        Check(workflow.HasMo2CaptureAttempt && workflow.HasRecoveryJournal,
            "MO2 public session not bound");
        // No real game launch: prove the same restart entry point handles
        // an interrupted unlaunched attempt, then a completed retirement
        // with its package journal still present.
        workflow.ResetMo2AttemptForRestart(selection);
        Check(!workflow.HasRecoveryJournal, "Unlaunched capture reset kept its package journal");
        var second = await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(package, game, stack,
            Guid.NewGuid().ToString("N"), localAppData: local);
        workflow.BeginMo2CaptureAttempt(selection, second);
        Mo2ProfilerOverlayBuilder.ActivatePhysicalCetForLaunch(second, stack);
        Mo2ProfilerOverlayBuilder.RecordTestLaunchPhase(second, "prepared", "test-launch-pending");
        using (var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/d /c exit 17")
            { UseShellExecute = false, CreateNoWindow = true })!)
        {
            child.WaitForExit();
            Mo2ProfilerOverlayBuilder.RecordTestLaunchPhase(second, "test-launch-pending", "test-launched", child.Id);
        }
        Mo2ProfilerOverlayBuilder.RetireCompletedTest(second);
        Check(workflow.ResumeMo2CaptureAttempt(selection) is null &&
            workflow.ResumeMo2CaptureForReset(selection) is not null,
            "Retired incomplete deployment was admitted for collection or could not resume reset");
        workflow.ResetMo2AttemptForRestart(selection);
        Check(!workflow.HasRecoveryJournal, "Interrupted retirement did not release its package journal");
        var third = await Mo2ProfilerOverlayBuilder.PrepareFromBundleAsync(package, game, stack,
            Guid.NewGuid().ToString("N"), localAppData: local);
        Mo2ProfilerOverlayBuilder.VerifyPrepared(third, stack);
        workflow.BeginMo2CaptureAttempt(selection, third);
        // A crash between prepared-layer retirement and package-journal
        // release must be as recoverable as the launched retirement case.
        Mo2ProfilerOverlayBuilder.RetireUnlaunched(third, local);
        string partial = Path.Combine(stack.OverwriteDirectory!,
            "red4ext/plugins/G-REDscript-Profiler/RESULTS/partial.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllText(partial, "incomplete capture scratch");
        Check(workflow.ResumeMo2CaptureForReset(selection) is not null,
            "Retired unlaunched attempt cannot resume reset");
        workflow.ResetMo2AttemptForRestart(selection);
        Check(!File.Exists(partial) && !workflow.HasRecoveryJournal,
            "Retired unlaunched reset left partial output or capture state");
        Console.WriteLine("PASS MO2 unlaunched/retired interrupted attempts recover and fresh owner layer prepares");
        Check(!workflow.HasRecoveryJournal && Sha256(asi) == original && HostRestored() &&
            !File.Exists(marker) && !File.Exists(red) && Sha256(red4Path) == red4Hash, "MO2 unlaunched session retirement");
        Console.WriteLine("PASS CP2.5 actual framework identity, public MO2 preparation, session binding and unlaunched retirement");
    }

    private static string Sha256(string file)
    {
        using var source = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
    }
}
