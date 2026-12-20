using System.Diagnostics;
using System.Security.Principal;
using GTotalOptimizer.Core;

namespace GTotalOptimizer.App;

// One explicit VERIFY authorizes this narrow setup operation. The normal
// desktop app stays unelevated; MO2 and its game child inherit one admin token.
internal static class Mo2StartupController
{
    internal const string CliSwitch = "--mo2-verify-start";

    internal static async Task StartAsync(string packageRoot, string folder, string instanceFolder)
    {
        var host = Path.Combine(packageRoot, PortablePackagePaths.RootLauncherName);
        var psi = new ProcessStartInfo(host)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = packageRoot,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        psi.ArgumentList.Add(CliSwitch);
        psi.ArgumentList.Add(folder);
        psi.ArgumentList.Add(instanceFolder);
        using var controller = Process.Start(psi) ??
            throw new InvalidOperationException("Windows could not start MO2 setup.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await controller.WaitForExitAsync(timeout.Token);
        if (controller.ExitCode != 0)
            throw new InvalidOperationException(controller.ExitCode switch
            {
                10 => "Administrator permission was not granted.",
                11 => "Select a valid MO2 installation and instance.",
                12 => "Close Cyberpunk before verifying MO2.",
                13 => "Another MO2 installation is running. Close it before continuing.",
                14 => "MO2 could not close normally. Check its window.",
                15 => "MO2 could not start.",
                16 => "MO2 setup failed. Check the installation and bridge files.",
                _ => "MO2 setup failed (code " + controller.ExitCode + ")."
            });
    }

    internal static int ExecuteElevated(string folder, string instanceFolder)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                return 10;
            var location = Mo2InstallLocator.Inspect(folder, instanceFolder);
            if (!location.HasConfiguration || location.InstanceFolder is null ||
                !string.Equals(Path.GetFullPath(instanceFolder), Path.GetFullPath(location.InstanceFolder),
                    StringComparison.OrdinalIgnoreCase))
                return 11;
            var exe = Path.GetFullPath(Path.Combine(folder, "ModOrganizer.exe"));
            if (!File.Exists(exe)) return 11;
            if (!location.IsPortable)
            {
                // Upstream -i accepts a global instance NAME, not a custom path.
                var parent = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "ModOrganizer");
                if (!string.Equals(Path.GetDirectoryName(location.InstanceFolder), parent,
                        StringComparison.OrdinalIgnoreCase)) return 11;
            }
            if (GameRunning()) return 12;
            var processes = Process.GetProcessesByName("ModOrganizer");
            try
            {
                // Do not close an unrelated installation, force kill, or
                // interrupt a running game. Refuse if normal shutdown fails.
                foreach (var process in processes)
                {
                    if (!string.Equals(Mo2ProcessIdentity.Image(process.Id), exe,
                            StringComparison.OrdinalIgnoreCase)) return 13;
                }
                foreach (var process in processes)
                {
                    if (process.HasExited) continue;
                    if (!process.CloseMainWindow() || !process.WaitForExit(10000)) return 14;
                }
            }
            finally { foreach (var process in processes) process.Dispose(); }
            if (GameRunning()) return 12;
            // Pending launch requests retired by RESTORE are only archived
            // now, when the old MO2 process cannot act on them.
            Mo2ProfilerOverlayBuilder.CompleteDeferredRestore();
            Mo2CompanionInstaller.Install(folder,
                Path.Combine(AppContext.BaseDirectory, "mo2", "gco_mo2_bridge.py"));
            var start = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                WorkingDirectory = folder
            };
            // MO2 2.5.2 treats "-i" with no value as a query and exits
            // before showing the window. Portable instances use MO2's normal
            // current-instance/portable-lock behavior; only global instances
            // take -i <name>.
            foreach (var argument in Mo2LaunchArguments.For(location))
                start.ArgumentList.Add(argument);
            // The already-approved VERIFY token authorizes only this exact
            // GCO package's existing frame controller. The MO2 bridge never
            // accepts an executable path or command line from a request.
            var package = PortablePackagePaths.CurrentPackageRoot();
            if (!ComponentBundleVerifier.Inspect(package).Ready) return 16;
            string Seal(string path) => Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
            var launcher = Path.Combine(package, PortablePackagePaths.RootLauncherName);
            var managed = Path.Combine(package, "app", PortablePackagePaths.ManagedExecutableName);
            start.Environment["GCO_VERIFIED_PACKAGE_ROOT"] = package;
            start.Environment["GCO_VERIFIED_MO2_INSTANCE"] = location.InstanceFolder;
            start.Environment["GCO_VERIFIED_LAUNCHER_SHA256"] = Seal(launcher);
            start.Environment["GCO_VERIFIED_APP_SHA256"] = Seal(managed);
            using var launched = Process.Start(start);
            return launched is null ? 15 : 0;
        }
        catch (Exception ex)
        {
            Trace.TraceError("MO2 startup: " + ex);
            return 16;
        }
    }

    private static bool GameRunning()
    {
        var games = Process.GetProcessesByName("Cyberpunk2077");
        try { return games.Length != 0; }
        finally { foreach (var game in games) game.Dispose(); }
    }
}
