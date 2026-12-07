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
            // Exercise the same admission predicate and refusal used by Analyze
            // and Generate, before support payload staging or publication.
            void VerifyNoWork(string label)
            {
                var noWork = new CombinedPassAvailability(0, 0, []);
                Check(!noWork.HasNewOptimizations, label + ": support-only work unlocked Generate.");
                bool refused = false;
                try { noWork.RequireNewOptimizations(); }
                catch (NoNewOptimizationsException) { refused = true; }
                Check(refused, label + ": support-only generation was not refused.");
            }
            VerifyNoWork("missing controller");
            Check(!Directory.EnumerateFileSystemEntries(overlay).Any(),
                "No-op admission staged controller support.");
            foreach (var realWork in new[]
            {
                new CombinedPassAvailability(1, 0, []),
                new CombinedPassAvailability(0, 1, []),
                new CombinedPassAvailability(0, 0, []) { NativeRuntimeReplacementAvailable = true }
            })
            {
                Check(realWork.HasNewOptimizations, "Genuine work must unlock Generate.");
                realWork.RequireNewOptimizations();
            }
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            controller.Stage(overlay, owners);
            string iniText(string root) => File.ReadAllText(Path.Combine(root, ControllerPayload.IniPath))
                .Replace("\r\n", "\n").Trim();
            Check(iniText(overlay) == "[Controller]\nKeepEnabled=0",
                "New owner must default to automatic dormancy.");
            Check(File.ReadAllBytes(Path.Combine(overlay, ControllerPayload.DllPath)).SequenceEqual(
                File.ReadAllBytes(Path.Combine(package, ControllerPayload.BundledDll))) &&
                File.ReadAllBytes(Path.Combine(overlay, ControllerPayload.IniPath)).SequenceEqual(
                File.ReadAllBytes(Path.Combine(package, ControllerPayload.BundledIni))),
                "Generation must preserve exact verified DLL and automatic INI bytes.");
            Check(owners.Count == 2 && owners.Values.All(v => v == "G-Controller"), "Owner pair incomplete.");
            string zip = Path.Combine(work, "pass.zip");
            ZipFile.CreateFromDirectory(overlay, zip);
            Check(CombinedPassOutputInspector.Validate(zip) == 2, "Controller pair failed final pass validation.");
            Check(Mo2PassDeployment.DirectPaths(owners.Keys,
                new Dictionary<string, bool>()).Count == 0, "New owner must default to MO2.");
            ZipFile.ExtractToDirectory(zip, game);
            string ini = Path.Combine(game, ControllerPayload.IniPath);
            File.WriteAllText(ini, "[Controller]\nKeepEnabled=1\n");
            // Exact installed DLL and custom INI are not a new optimization,
            // but must never veto delivery in an otherwise generated pass.
            VerifyNoWork("exact DLL and custom INI");
            void VerifyRequiredPair(string label)
            {
                string staged = Path.Combine(work, "stage-" + label);
                Directory.CreateDirectory(staged);
                var stagedOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                controller.Stage(staged, stagedOwners);
                string pass = Path.Combine(work, label + ".zip");
                ZipFile.CreateFromDirectory(staged, pass);
                Check(CombinedPassOutputInspector.Validate(pass) == 2, label + ": required ZIP pair absent.");
                using var archive = ZipFile.OpenRead(pass);
                foreach (string relative in new[] { ControllerPayload.DllPath, ControllerPayload.IniPath })
                {
                    using var entry = archive.GetEntry(relative)!.Open();
                    using var output = new MemoryStream();
                    entry.CopyTo(output);
                    Check(output.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(package,
                        ControllerPayload.BundlePrefix + Path.GetFileName(relative)))),
                        label + ": packaged bytes differ.");
                }
            }
            VerifyRequiredPair("installed-custom-ini");
            Check(File.ReadAllText(ini).Contains("KeepEnabled=1"), "Generation mutated installed INI.");
            File.WriteAllBytes(Path.Combine(game, ControllerPayload.DllPath), [1,2,3]);
            VerifyNoWork("old or foreign DLL");
            VerifyRequiredPair("installed-old-dll");
            Directory.Delete(Path.Combine(game, ControllerPayload.OwnerDirectory), true);
            string foreign = Path.Combine(effective, ControllerPayload.OwnerDirectory);
            Directory.CreateDirectory(foreign);
            VerifyNoWork("empty owner directory");
            VerifyRequiredPair("empty-directory");
            File.WriteAllText(Path.Combine(foreign, "G-Controller.ini"), "owner custom");
            VerifyNoWork("partial virtual owner");
            VerifyRequiredPair("partial-owner");
            Check(File.ReadAllText(Path.Combine(foreign, "G-Controller.ini")) == "owner custom",
                "Generation mutated partial installed owner.");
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
            Console.WriteLine("PASS automatic controller delivery with automatic dormancy default, co-located native identity, tamper/unknown DLL refusal, mandatory game ZIP delivery across installed/partial/empty states, MO2 routing, no support-only admission for any controller state and incomplete archive refusal");
        }
        finally { Directory.Delete(work, true); }
    }
}
