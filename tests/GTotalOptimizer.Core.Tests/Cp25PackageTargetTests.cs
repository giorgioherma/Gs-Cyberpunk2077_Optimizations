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
                targetCET = new { version = "1.38.1", officialSha256 = FrameworkPreflight.Cp25CetSha256, profilerSha256 = cetHash }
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
            Check(!workflow.InspectFrameworks(game).Ready && workflow.InspectFrameworks(game).Target == FrameworkTarget.Cyberpunk25,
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
