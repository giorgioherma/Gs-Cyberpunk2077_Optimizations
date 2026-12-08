using GTotalOptimizer.Core;

internal static class Mo2CompanionInstallerTests
{
    public static void RunCrossTarget()
    {
        var root = Path.Combine(Path.GetTempPath(), "gco-mo2-cross-target-" + Guid.NewGuid().ToString("N"));
        try
        {
            var app = Path.Combine(root, "app");
            var plugins = Path.Combine(app, "plugins");
            Directory.CreateDirectory(plugins);
            File.WriteAllText(Path.Combine(app, "ModOrganizer.exe"), "inert test executable");
            var target = Path.Combine(plugins, "gco_mo2_bridge.py");
            var source25 = Path.Combine(root, "cp25.py");
            var source231 = Path.Combine(root, "cp231.py");
            var foreign = Path.Combine(plugins, "other.py");
            File.WriteAllText(foreign, "foreign plugin");
            var bridge25 = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
                "integrations", "mo2", "gco_mo2_bridge.py")).Replace("\r\n", "\n");
            if (bridge25.Split("Gs-Cyberpunk2077_Optimizer_v2.5.exe", StringSplitOptions.None).Length != 3)
                throw new InvalidDataException("CP2.5 bridge fixture launcher references changed");
            var bridge231 = bridge25.Replace("Gs-Cyberpunk2077_Optimizer_v2.5.exe",
                "Gs-Cyberpunk2077_Optimizer_v2.31.exe");
            static string Hash(string s) => Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)));
            if (!Hash(bridge25).Equals("5c0a3a4b1100615cab138fce28deec5741a812468108f076cb86b2941eea5cff",
                    StringComparison.OrdinalIgnoreCase) ||
                !Hash(bridge231).Equals("5e286bcdda991373a3337d85f2347e28ad666a50888ec677926bbb7fb5af35fa",
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Cross-target bridge fixture does not match the two exact published sources");
            File.WriteAllText(source25, bridge25);
            File.WriteAllText(source231, bridge231);
            // Simulate the installed CP2.31 bridge, including checkout CRLF.
            File.WriteAllText(target, bridge231.Replace("\n", "\r\n"));
            Mo2CompanionInstaller.Install(app, source25);
            if (!File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source25)))
                throw new InvalidDataException("CP2.31 to CP2.5 bridge replacement failed");
            // Exercise the same corrected ownership implementation in the reverse direction.
            Mo2CompanionInstaller.Install(app, source231);
            Mo2CompanionInstaller.Install(app, source25);
            Mo2CompanionInstaller.Install(app, source25);
            if (!File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source25)) ||
                File.ReadAllText(foreign) != "foreign plugin" || Directory.GetFiles(plugins).Length != 2)
                throw new InvalidDataException("Cross-target replacement damaged unrelated files or left staging");
            var modified = bridge25 + "\n# user modification\n";
            File.WriteAllText(target, modified);
            try
            {
                Mo2CompanionInstaller.Install(app, source231);
                throw new InvalidDataException("Modified official bridge was admitted");
            }
            catch (Mo2CompanionInstaller.BridgeOwnershipException)
            {
                if (File.ReadAllText(target) != modified)
                    throw new InvalidDataException("Modified bridge was overwritten");
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        Console.WriteLine("PASS exact official CP2.31/CP2.5 bridge switch, CRLF normalization, idempotence and modified-bridge refusal");
    }

    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "gco-mo2-install-" + Guid.NewGuid().ToString("N"));
        try
        {
            string app = Path.Combine(root, "app");
            string plugins = Path.Combine(app, "plugins");
            Directory.CreateDirectory(plugins);
            string exe = Path.Combine(app, "ModOrganizer.exe");
            string source = Path.Combine(root, "bridge.py");
            string target = Path.Combine(plugins, "gco_mo2_bridge.py");
            string foreign = Path.Combine(plugins, "other.py");
            File.WriteAllText(exe, "test executable");
            File.WriteAllText(source, "test bridge");
            File.WriteAllText(foreign, "foreign plugin");
            Mo2CompanionInstaller.Install(app, source);
            Mo2CompanionInstaller.Install(app, source);
            if (File.ReadAllText(target) != "test bridge" || File.ReadAllText(foreign) != "foreign plugin" ||
                File.ReadAllText(exe) != "test executable" || Directory.GetFiles(plugins).Length != 2)
                throw new InvalidDataException("MO2 companion copy changed unrelated files or left staging");
            File.WriteAllText(target, "custom bridge");
            bool refused = false;
            try { Mo2CompanionInstaller.Install(app, source); }
            catch (InvalidOperationException) { refused = true; }
            if (!refused || File.ReadAllText(target) != "custom bridge")
                throw new InvalidDataException("MO2 companion overwritten");
            refused = false;
            try { Mo2CompanionInstaller.Install(root, source); }
            catch (InvalidOperationException) { refused = true; }
            if (!refused) throw new InvalidDataException("Foreign folder accepted");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        Console.WriteLine("PASS explicit companion install, idempotence and foreign-file preservation");
    }
}
