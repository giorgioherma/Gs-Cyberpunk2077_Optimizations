using GTotalOptimizer.Core;
using System.IO.Compression;
using System.Text.Json;

internal static class ControllerPayloadContract
{
    internal static void Run(string package)
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException(detail);
        }
        var controller = ControllerPayload.Load(package) ??
            throw new InvalidDataException("Actual G-Controller bundle absent.");
        Check(!File.Exists(Path.Combine(package, "G-Controller.zip")), "Redundant root controller ZIP.");
        Check(File.Exists(Path.Combine(package, ControllerPayload.BundledDll)) &&
              File.Exists(Path.Combine(package, ControllerPayload.BundledIni)), "Native component pair missing.");
        string work = Path.Combine(Path.GetTempPath(), "gco-controller-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(work, "game"), effective = Path.Combine(work, "effective"),
            overlay = Path.Combine(work, "overlay");
        Directory.CreateDirectory(game); Directory.CreateDirectory(effective); Directory.CreateDirectory(overlay);
        try
        {
            Check(controller.CanStage(game, effective), "New controller owner unavailable.");
            Check(new CombinedPassAvailability(0, 0, [])
                { ControllerPayloadAvailable = true }.HasNewOptimizations,
                "Automatic controller delivery must make Generate available without checking the startup setting.");
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            controller.Stage(game, effective, overlay, owners);
            string iniText(string root) => File.ReadAllText(Path.Combine(root, ControllerPayload.IniPath))
                .Replace("\r\n", "\n").Trim();
            Check(iniText(overlay) == "[Controller]\nStartEnabled=0", "Unchecked startup must still include controller, initially OFF.");
            string activeOverlay = Path.Combine(work, "active-overlay");
            Directory.CreateDirectory(activeOverlay);
            var activeOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            controller.Stage(game, effective, activeOverlay, activeOwners, startEnabled: true);
            Check(activeOwners.Count == 2 && iniText(activeOverlay) == "[Controller]\nStartEnabled=1",
                "Checked startup must include the same owner, initially ON.");
            Check(File.ReadAllBytes(Path.Combine(activeOverlay, ControllerPayload.DllPath)).SequenceEqual(
                File.ReadAllBytes(Path.Combine(overlay, ControllerPayload.DllPath))),
                "Startup preference changed the native DLL.");
            Check(File.ReadAllText(Path.Combine(package, ControllerPayload.BundledIni)).Contains("StartEnabled=0"),
                "Generation mutated the verified default template.");
            Check(owners.Count == 2 && owners.Values.All(v => v == "G-Controller"), "Owner pair incomplete.");
            string zip = Path.Combine(work, "pass.zip");
            ZipFile.CreateFromDirectory(overlay, zip);
            Check(CombinedPassOutputInspector.Validate(zip) == 2, "Controller pair failed final pass validation.");
            Check(Mo2PassDeployment.DirectPaths(owners.Keys,
                new Dictionary<string, bool>()).Count == 0, "New owner must default to MO2.");
            ZipFile.ExtractToDirectory(zip, game);
            string ini = Path.Combine(game, ControllerPayload.IniPath);
            File.WriteAllText(ini, "[Controller]\nStartEnabled=1\n");
            Check(!controller.CanStage(game, effective), "Installed controller must not be emitted again.");
            Check(File.ReadAllText(ini).Contains("StartEnabled=1"), "Mutable setting was changed.");
            Directory.Delete(Path.Combine(game, ControllerPayload.OwnerDirectory), true);
            string foreign = Path.Combine(effective, ControllerPayload.OwnerDirectory);
            Directory.CreateDirectory(foreign);
            File.WriteAllText(Path.Combine(foreign, "G-Controller.ini"), "owner custom");
            Check(!controller.CanStage(game, effective), "Partial virtual owner must be preserved.");
            string partial = Path.Combine(work, "partial.zip");
            using (var z = ZipFile.Open(partial, ZipArchiveMode.Create))
            using (var s = z.CreateEntry(ControllerPayload.DllPath).Open()) s.WriteByte(1);
            bool refused = false;
            try { CombinedPassOutputInspector.Validate(partial); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, "Incomplete controller pair was accepted.");
            // Exercise the shipped native layout against the same manifest and
            // exact bytes in a disposable copy. Never alter the real package.
            string fixture = Path.Combine(work, "bundle");
            const string manifestPath = "components/manifest.json";
            string engine = ControllerPayload.BundlePrefix + "G-Engine.dll";
            foreach (string relative in new[] { manifestPath, engine, ControllerPayload.BundledDll, ControllerPayload.BundledIni })
            {
                string to = Path.Combine(fixture, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(Path.Combine(package, relative), to);
            }
            using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, manifestPath)));
            var root = manifest.RootElement;
            string? expectedEngine = NativeRuntimeReplacement.VerifyCp25Bundle(fixture, root);
            Check(expectedEngine is not null, "Co-located controller displaced G-Engine.");
            void Refuse(Action validate)
            {
                try { validate(); }
                catch (Exception ex) when (ex is InvalidDataException or IOException) { return; }
                throw new InvalidDataException("Invalid native component inventory accepted.");
            }
            string unknown = Path.Combine(fixture, ControllerPayload.BundlePrefix, "Unknown.dll");
            File.Copy(Path.Combine(fixture, engine), unknown);
            Refuse(() => NativeRuntimeReplacement.VerifyCp25Bundle(fixture, root));
            File.Delete(unknown);
            string fixtureIni = Path.Combine(fixture, ControllerPayload.BundledIni);
            File.AppendAllText(fixtureIni, "tampered");
            Refuse(() => NativeRuntimeReplacement.VerifyCp25Bundle(fixture, root));
            File.Copy(Path.Combine(package, ControllerPayload.BundledIni), fixtureIni, true);
            Check(NativeRuntimeReplacement.VerifyCp25Bundle(fixture, root) == expectedEngine,
                "Restored pair failed independent engine verification.");
            Console.WriteLine("PASS automatic controller delivery with both startup states, co-located native identity, tamper/unknown DLL refusal, game ZIP, MO2 routing, idempotence and partial refusal");
        }
        finally { Directory.Delete(work, true); }
    }
}
