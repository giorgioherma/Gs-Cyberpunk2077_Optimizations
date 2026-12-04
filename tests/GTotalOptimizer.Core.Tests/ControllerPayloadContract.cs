using GTotalOptimizer.Core;
using System.IO.Compression;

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
        string work = Path.Combine(Path.GetTempPath(), "gco-controller-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(work, "game"), effective = Path.Combine(work, "effective"),
            overlay = Path.Combine(work, "overlay");
        Directory.CreateDirectory(game); Directory.CreateDirectory(effective); Directory.CreateDirectory(overlay);
        try
        {
            Check(controller.CanStage(game, effective), "New controller owner unavailable.");
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            controller.Stage(game, effective, overlay, owners);
            Check(owners.Count == 2 && owners.Values.All(v => v == "G-Controller"), "Owner pair incomplete.");
            string zip = Path.Combine(work, "pass.zip");
            ZipFile.CreateFromDirectory(overlay, zip);
            Check(CombinedPassOutputInspector.Validate(zip) == 2, "Controller pair failed final pass validation.");
            Check(Mo2PassDeployment.DirectPaths(owners.Keys,
                new Dictionary<string, bool>()).Count == 0, "New owner must default to MO2.");
            ZipFile.ExtractToDirectory(zip, game);
            string ini = Path.Combine(game, ControllerPayload.IniPath);
            File.WriteAllText(ini, "[Controller]\nKeepEnabled=1\n");
            Check(!controller.CanStage(game, effective), "Installed controller must not be emitted again.");
            Check(File.ReadAllText(ini).Contains("KeepEnabled=1"), "Mutable setting was changed.");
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
            Console.WriteLine("PASS actual bundled G-Controller game ZIP, owner pair, MO2 routing, idempotence, mutable INI and partial refusal");
        }
        finally { Directory.Delete(work, true); }
    }
}
