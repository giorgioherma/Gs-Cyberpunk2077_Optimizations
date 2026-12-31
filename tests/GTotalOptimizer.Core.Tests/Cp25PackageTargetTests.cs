using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GTotalOptimizer.Core;

internal static class Cp25PackageTargetTests
{
    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidDataException(message);
    }

    internal static void Run()
    {
        Mo2ProfileSelectionTests.RunMixedLayouts();
        var idleOwners = new LiveProfilerState("PROFILER_ACTIVE", true, false,
            "INSTALLED_CURRENT", true, false);
        var attempt = new CollectedCaptureIndex(new string('e', 32), @"C:\fixture",
            null, null, null);
        Check(CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt) &&
            CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners with { CetCaptureReady = true }, attempt) &&
            CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt with { CollectInvoked = true }),
            "Empty, partial and failed incomplete attempts must reset");
        Check(!CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners with {
                CetCaptureReady = true, GrspCaptureReady = true }, attempt) &&
            !CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt, true, true) &&
            !CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, attempt with { CollectionAttempted = true }) &&
            !CaptureAdmissionPolicy.ShouldResetClosedAttempt(null, attempt) &&
            !CaptureAdmissionPolicy.ShouldResetClosedAttempt(idleOwners, null),
            "Complete, staged, sealed or unknown attempts must not be discarded");
        Console.WriteLine("PASS closed capture reset distinguishes incomplete, full, sealed and unknown evidence");
        // Framework release admission is distinct from the immutable owner
        // build/SDK provenance in the package manifest.
        var evidence = new GameFrameworkEvidence(
            new(true, "2.5") { Sha256 = FrameworkPreflight.Cp25GameSha256, FileVersion = FrameworkPreflight.Cp25GameFileVersion },
            new(true, "1.38.1") { Sha256 = FrameworkPreflight.Cp25CetSha256 },
            new(true, null), new(true, "1.31.0"), new(true, "0.5.32"));
        var unreadable = FrameworkPreflight.Evaluate(evidence with
        {
            Game = evidence.Game with { Sha256 = null, Diagnostic = "Sharing violation", SourcePath = @"F:\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe" }
        }, FrameworkTarget.Cyberpunk25);
        Check(!unreadable.Ready && unreadable.Gates.All(g => g.Ready) &&
            unreadable.Detail.Contains("could not read executable SHA-256") &&
            unreadable.Detail.Contains("Sharing violation") && !unreadable.Detail.Contains("hash mismatch") &&
            UserFacingConsoleText.FrameworkGuidance(unreadable).Contains("REFRESH/VERIFY"),
            "Unreadable supported executable must not masquerade as an incompatible hash");
        var wrongHash = FrameworkPreflight.Evaluate(evidence with
        {
            Game = evidence.Game with { Sha256 = new string('0', 64) }
        }, FrameworkTarget.Cyberpunk25);
        Check(!wrongHash.Ready && wrongHash.Detail.Contains("hash mismatch") &&
            wrongHash.Detail.Contains("expected " + FrameworkPreflight.Cp25GameSha256) &&
            UserFacingConsoleText.FrameworkGuidance(wrongHash).Contains("verify game files"),
            "Changed image must be refused with an actionable diagnostic");
        var acceptedCet1381 = FrameworkPreflight.Evaluate(evidence, FrameworkTarget.Cyberpunk25);
        Check(acceptedCet1381.Ready &&
            acceptedCet1381.Gates.Single(g => g.Name == "CET").Required == "1.38.1",
            "Exact canonical CET 1.38.1 build must remain admitted and identify its installed version");
        var cet1380 = evidence with
        {
            Cet = new(true, "1.38.0") { Sha256 = FrameworkPreflight.Cp25Cet1380Sha256 }
        };
        var acceptedCet1380 = FrameworkPreflight.Evaluate(cet1380, FrameworkTarget.Cyberpunk25);
        Check(acceptedCet1380.Ready &&
            acceptedCet1380.Gates.Single(g => g.Name == "CET").Required == "1.38.0",
            "Official CET 1.38.0 exact version/hash pair refused: " + acceptedCet1380.Detail);
        var cet1380WrongHash = FrameworkPreflight.Evaluate(cet1380 with
        {
            Cet = cet1380.Cet with { Sha256 = new string('0', 64) }
        }, FrameworkTarget.Cyberpunk25);
        var cetCrossedHash = FrameworkPreflight.Evaluate(evidence with
        {
            Cet = new(true, "1.38.1") { Sha256 = FrameworkPreflight.Cp25Cet1380Sha256 }
        }, FrameworkTarget.Cyberpunk25);
        var cetUnknown = FrameworkPreflight.Evaluate(evidence with
        {
            Cet = new(true, "1.38.2") { Sha256 = FrameworkPreflight.Cp25CetSha256 }
        }, FrameworkTarget.Cyberpunk25);
        Check(!cet1380WrongHash.Ready && !cet1380WrongHash.Gates.Single(g => g.Name == "CET").Ready &&
            !cetCrossedHash.Ready && !cetCrossedHash.Gates.Single(g => g.Name == "CET").Ready &&
            !cetUnknown.Ready && !cetUnknown.Gates.Single(g => g.Name == "CET").Ready &&
            cetUnknown.Gates.Single(g => g.Name == "CET").Required == "1.38.1 or 1.38.0",
            "Wrong hash/version pairing or unreviewed CET version accepted");
        foreach (string version in new[] { "1.31.0", "1.31.1" })
        {
            var accepted = FrameworkPreflight.Evaluate(evidence with { Red4ext = new(true, version) }, FrameworkTarget.Cyberpunk25);
            Check(accepted.Ready && accepted.Gates.Single(g => g.Name == "RED4ext").Required == version,
                "Supported CP2.5 RED4ext refused: " + version + ": " + accepted.Detail);
        }
        foreach (string? version in new string?[] { null, "1.30.0", "1.31.2", "1.32.0", "2.0.0" })
        {
            var refused = FrameworkPreflight.Evaluate(evidence with { Red4ext = new(true, version) }, FrameworkTarget.Cyberpunk25);
            Check(!refused.Ready && !refused.Gates.Single(g => g.Name == "RED4ext").Ready,
                "Unreviewed RED4ext accepted: " + version);
        }
        Check(!FrameworkPreflight.Evaluate(evidence with { Red4ext = new(false, "1.31.1") }, FrameworkTarget.Cyberpunk25).Ready,
            "Missing RED4ext accepted");
        Check(!FrameworkPreflight.Evaluate(evidence with { Red4ext = new(true, "1.31.1", false) }, FrameworkTarget.Cyberpunk25).Ready,
            "Incompatible RED4ext accepted");
        var legacy = new GameFrameworkEvidence(new(true, "2.31"), new(true, "1.37.1"),
            new(true, null), new(true, "1.30.0"), new(true, "0.5.31"));
        Check(FrameworkPreflight.Evaluate(legacy).Ready &&
            !FrameworkPreflight.Evaluate(legacy with { Red4ext = new(true, "1.31.1") }).Ready,
            "CP2.31 admission changed");
        Console.WriteLine("PASS RED4ext 1.31.0/1.31.1 explicit CP2.5 admission, unknown/missing/incompatible refusal, unchanged CP2.31");
        string root = Path.Combine(Path.GetTempPath(), "gco-cp25-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Write(string relative, string data)
            {
                string path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, data);
            }
            var paths = new[] {
                "components/cet/payload/cyber_engine_tweaks.PROFILER.dll",
                "components/cet/payload/0-Engine/modules/G-CET/Scheduler.lua",
                "components/cet/payload/CETProfilerControls/init.lua",
                "components/grsp/payload/G-REDscript-Profiler.dll",
                "components/presentmon/PresentMon.exe"
            };
            foreach (var path in paths) Write(path, "inert fixture " + path);
            string cetHash = Hash(Path.Combine(root, paths[0]));
            string grHash = Hash(Path.Combine(root, paths[3]));
            string cetExe = "components/cet/G-CET-Runtime-Profiler.exe";
            string grExe = "components/grsp/G-REDscript-Profiler.exe";
            Write(cetExe, "inert cet manager");
            Write(grExe, "inert grsp manager");
            var frameworks = new {
                gameFileVersion = FrameworkPreflight.Cp25GameFileVersion,
                gameExecutableSha256 = FrameworkPreflight.Cp25GameSha256,
                cetVersion = "1.38.1", cetOfficialSha256 = FrameworkPreflight.Cp25CetSha256,
                red4extVersion = "1.31.0", redscriptVersion = "0.5.32",
                sccExeSha256 = RedscriptCompilerFingerprints.Official032Exe,
                sccLibrarySha256 = RedscriptCompilerFingerprints.Official032Library,
                addressMapSha256 = FrameworkPreflight.Cp25AddressMapSha256
            };
            var cetOwner = JsonSerializer.Serialize(new {
                targetGame = "2.5", nativeStagingRequired = false,
                targetCET = new {
                    version = "1.38.1", officialSha256 = FrameworkPreflight.Cp25CetSha256,
                    compatibleOfficialBuilds = new[] { new {
                        version = "1.38.0", officialSha256 = FrameworkPreflight.Cp25Cet1380Sha256
                    } },
                    profilerSha256 = cetHash
                }
            });
            var grOwner = JsonSerializer.Serialize(new {
                experimental_runtime_target = new { game = "2.5", game_file_version = frameworks.gameFileVersion,
                    red4ext = "1.31.0", executable_sha256 = frameworks.gameExecutableSha256,
                    address_map_sha256 = frameworks.addressMapSha256 },
                gco_native_sha256 = grHash, gco_native_staging_required = false
            });
            Write("components/cet/MANIFEST.json", cetOwner);
            Write("components/grsp/MANIFEST.json", grOwner);
            var items = new[] {
                new { id = "cet", executable = cetExe, sha256 = Hash(Path.Combine(root, cetExe)),
                    sourceCommit = new string('a',40), nativeSourceCommit = new string('b',40),
                    nativeSha256 = cetHash, ciRun = 1, artifactId = 2, releaseSha256 = new string('a',64) },
                new { id = "grsp", executable = grExe, sha256 = Hash(Path.Combine(root, grExe)),
                    sourceCommit = new string('c',40), nativeSourceCommit = new string('d',40),
                    nativeSha256 = grHash, ciRun = 3, artifactId = 4, releaseSha256 = new string('b',64) }
            };
            JsonObject manifest = JsonSerializer.SerializeToNode(new {
                schemaVersion = 3, targetGame = "2.5", frameworks, components = items,
                payloads = paths.Concat(new[] { "components/cet/MANIFEST.json", "components/grsp/MANIFEST.json" })
                    .Select(path => new { path, sha256 = Hash(Path.Combine(root,path)) })
            })!.AsObject();
            void Save(JsonObject doc) => Write("components/manifest.json", doc.ToJsonString());
            Save(manifest);
            var admitted = ComponentBundleVerifier.Inspect(root);
            Check(admitted.Ready && admitted.Target == FrameworkTarget.Cyberpunk25 &&
                admitted.ManifestSha256?.Length == 64, "Valid CP2.5 bundle refused: " + admitted.Detail);
            void Refuse(Action<JsonObject> change, string message)
            {
                var copy = manifest.DeepClone().AsObject();
                change(copy);
                Save(copy);
                Check(!ComponentBundleVerifier.Inspect(root).Ready, message);
                Save(manifest);
            }
            Refuse(x => x["targetGame"] = "2.31", "Wrong target accepted");
            Refuse(x => x["frameworks"]!["sccLibrarySha256"] = RedscriptCompilerFingerprints.Official031Library, "Mixed compiler accepted");
            Refuse(x => x["components"]![1]!["nativeSha256"] = cetHash, "Wrong GRSP native identity accepted");
            Refuse(x => x["components"]![1]!["ciRun"] = 0, "Missing GRSP producer accepted");
            Refuse(x => { x["schemaVersion"] = 2; x.Remove("targetGame"); x["payloads"] = new JsonArray(x["payloads"]!.AsArray().Take(5).Select(y => y!.DeepClone()).ToArray()); }, "CP2.5 owner downgrade accepted");
            Write("components/grsp/MANIFEST.json", grOwner + " ");
            Check(!ComponentBundleVerifier.Inspect(root).Ready, "Changed owner manifest accepted");
            Write("components/grsp/MANIFEST.json", grOwner);
            string game = Path.Combine(root, "game");
            Directory.CreateDirectory(game);
            Write("RESULTS/GCO-active-profile-session.json", JsonSerializer.Serialize(new {
                gameRoot = game, stage = "both-installed", sessionId = new string('a',32),
                targetGame = "2.5", packageManifestSha256 = new string('0',64)
            }));
            var workflow = new UnifiedProfilerWorkflow(root);
            var installed = new LiveProfilerState("PROFILER_ACTIVE", true, false, "INSTALLED_CURRENT", true, false);
            Check(!workflow.HasInstalledFrameworkBaseline(game, installed), "Changed package inherited session");
            Check(workflow.RestoreActionAvailable(game) && workflow.ReadRecoveryGameRoot() == game, "Target refusal blocked recovery");
            var missingGame = FrameworkPreflight.Inspect(game, FrameworkTarget.Cyberpunk25);
            Check(!missingGame.Ready && missingGame.Target == FrameworkTarget.Cyberpunk25,
                "Missing live game did not use CP2.5 target");
            File.Delete(Path.Combine(root, "RESULTS/GCO-active-profile-session.json"));
            string id = new string('b', 32);
            CollectedCaptureStore.CreateDatedSessionFolder(root, id, DateTimeOffset.Now, game);
            var captured = CollectedCaptureStore.Read(root, game, id);
            Check(captured.TargetGame == "2.5" && captured.PackageManifestSha256 == admitted.ManifestSha256,
                "Capture did not retain package identity after journal retirement");
            // Match the package without pretending the inert game is executable.
            CollectedCaptureStore.RequirePackageIdentity(root, captured, verifyGame: false);
            void RequireRefusal(CollectedCaptureIndex index, bool verifyGame)
            {
                try { CollectedCaptureStore.RequirePackageIdentity(root, index, verifyGame: verifyGame); }
                catch (InvalidDataException) { return; }
                throw new InvalidDataException("Invalid capture target was accepted");
            }
            RequireRefusal(captured with { TargetGame = null, PackageManifestSha256 = null }, false);
            RequireRefusal(captured with { PackageManifestSha256 = new string('0',64) }, false);
            RequireRefusal(captured, true);
            // Evidence-only operations may reopen the exact existing capture
            // after the game becomes unavailable; execution admission may not.
            Write("RESULTS/GCO-active-profile-session.json", JsonSerializer.Serialize(new {
                gameRoot = game, stage = "capture-attempt", sessionId = id,
                targetGame = "2.5", packageManifestSha256 = admitted.ManifestSha256
            }));
            Check(workflow.ReadCollected(game, verifyHashes: true)?.SessionId == id,
                "Live executable refusal discarded the bound capture index");
            Check(!workflow.HasInstalledFrameworkBaseline(game, installed),
                "Evidence-only access authorized a new native execution");
            Check(workflow.RestoreActionAvailable(game), "Executable unavailable blocked restore");
            File.Delete(Path.Combine(root, "RESULTS/GCO-active-profile-session.json"));
            // Change the valid manifest without altering its semantics.
            Write("components/manifest.json", manifest.ToJsonString() + " ");
            RequireRefusal(captured, false);
            Save(manifest);
            const string nativePath = "components/cet-resolver/app/runtime/native/G-Engine.dll";
            Write(nativePath, "inert native development candidate");
            string engineHash = Hash(Path.Combine(root,nativePath));
            var nativeOwner = JsonSerializer.SerializeToNode(new {
                id = "cet-resolver", nativeTargetGame = "2.5", nativeAdmission = "admitted",
                nativeRuntimeValidated = false, privateDispatchAdmission = "refused",
                privateDispatchEvidence = "fixture: exact candidate gates closed",
                nativeAdmissionEvidence = "fixture: SDK build and test",
                nativeSourceCommit = new string('a',40), nativeOwnerCiRun = 5, nativeOwnerArtifactId = 6,
                nativeDeploymentPath = "red4ext/plugins/G-NativeRuntime/G-Engine.dll",
                nativeManifestPath = "red4ext/plugins/G-NativeRuntime/G-Native.locations",
                nativeSha256 = engineHash, files = new[] { new { path = nativePath, sha256 = engineHash } }
            })!.AsObject();
            manifest["analysisTools"] = new JsonArray(nativeOwner);
            string? NativeCheck(JsonObject value)
            {
                using var doc = JsonDocument.Parse(value.ToJsonString());
                return NativeRuntimeReplacement.VerifyCp25Bundle(root, doc.RootElement);
            }
            Check(NativeCheck(manifest) == engineHash.ToLowerInvariant(), "Development native identity refused");
            void RefuseNative(Action<JsonObject> change)
            {
                var copy = manifest.DeepClone().AsObject();
                change(copy["analysisTools"]![0]!.AsObject());
                try { NativeCheck(copy); }
                catch (InvalidDataException) { return; }
                throw new InvalidDataException("Invalid CP2.5 native admission accepted");
            }
            RefuseNative(x => x["nativeTargetGame"] = "2.31");
            RefuseNative(x => x["nativeAdmission"] = "pending");
            RefuseNative(x => x["privateDispatchAdmission"] = "admitted");
            RefuseNative(x => x["nativeRuntimeValidated"] = true);
            RefuseNative(x => x["nativeSha256"] = new string('0',64));
            RefuseNative(x => x["nativeAdmission"] = "refused");
            File.AppendAllText(Path.Combine(root,nativePath), "tampered");
            RefuseNative(_ => {});
            File.Delete(Path.Combine(root,nativePath));
            nativeOwner["nativeAdmission"] = "refused";
            nativeOwner["nativeSha256"] = null;
            nativeOwner["files"] = new JsonArray();
            Check(NativeCheck(manifest) is null, "Explicit no-native fallback refused");
            Console.WriteLine("PASS CP2.5 target, capture seal, independent recovery and native development admission");
        }
        finally { Directory.Delete(root, true); }
    }
}
