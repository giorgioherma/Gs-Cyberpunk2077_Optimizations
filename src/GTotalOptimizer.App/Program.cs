using System.Globalization;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using GTotalOptimizer.Core;
using GRedscript.Resolver;

namespace GTotalOptimizer.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Keep exact original headless verification and elevated PresentMon
        // control BEFORE initializing any desktop UI.
        if (args.Length == 1 && args[0] == "--verify-package")
        {
            var root = PortablePackagePaths.CurrentPackageRoot();
            var verification = ComponentBundleVerifier.Inspect(root);
            // REDscript must use the SAME single GCO self-contained .NET 10
            // runtime: Resolver's managed assembly sits beside the GUI and
            // is invoked in-process. Do not ship a second Resolver runtime.
            string resolverAssembly = typeof(RedscriptGenerationPlan).Assembly.Location;
            bool resolverInBundledApp = File.Exists(resolverAssembly) &&
                string.Equals(Path.GetDirectoryName(resolverAssembly),
                    AppContext.BaseDirectory.TrimEnd(
                        Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
            bool sharedNet10 = System.Runtime.InteropServices.RuntimeInformation
                .FrameworkDescription.StartsWith(".NET 10.", StringComparison.Ordinal);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                ok = verification.Ready && resolverInBundledApp && sharedNet10,
                root,
                manifest = Path.Combine(root, "components", "manifest.json"),
                process = Environment.ProcessPath,
                details = verification.Detail,
                redscriptResolverInSameProcess = resolverInBundledApp,
                sameBundledNet10Runtime = sharedNet10,
                redscriptResolverAssembly = Path.GetFileName(resolverAssembly)
            }));
            return verification.Ready && resolverInBundledApp && sharedNet10 ? 0 : 2;
        }

        // Verify actual UI operation, never visual design.
        if (args.Length == 1 &&
            (args[0] == "--verify-wpf-function" || args[0] == "--verify-wpf-ui" || args[0] == "--verify-border-ui"))
            return VerifyWpfUi();

        if (args.Length == 2 && args[0] == "--verify-installer-ui")
        {
            // Hosted Windows runners do not reliably persist Set-Culture to
            // subsequent pwsh/child processes. Establish the non-English
            // culture in the disposable packaged WPF verification process.
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
            {
                var culture = CultureInfo.GetCultureInfo("de-DE");
                CultureInfo.DefaultThreadCurrentCulture = culture;
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                if (CultureInfo.CurrentCulture.Name != "de-DE")
                    throw new InvalidOperationException("Packaged WPF test locale is not de-DE.");
                Console.WriteLine("PASS CP25_WPF_LOCALE de-DE (packaged process)");
            }
            return MainWindow.VerifyInstallerUi(args[1]);
        }

        if (args.Length == 1 && args[0] == "--verify-game-process-events")
            return VerifyGameProcessEvents();

        if (args.Length == 4 && args[0] == PresentMonCaptureController.CliSwitch)
            return PresentMonCaptureController.ExecuteElevated(args[1], args[2], args[3]);

        if (args.Length == 3 && args[0] == Mo2StartupController.CliSwitch)
            return Mo2StartupController.ExecuteElevated(args[1], args[2]);

        var app = new System.Windows.Application
        {
            ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose
        };
        app.Run(new MainWindow());
        return 0;
    }

    // Windows CI: exercise the real OS notification and process-handle exit
    // semantics without Cyberpunk or elevation. A missing WMI service is
    // supported: only the StartTrace portion falls back to slow polling.
    private static int VerifyGameProcessEvents()
    {
        try
        {
            // The ordinary stop path must NEVER enter ShellExecute(runas).
            // This exercises the shipped managed entrypoint, not a text scan.
            var extraElevationRefused = false;
            try
            {
                PresentMonCaptureController.RunAsync("unused", "unused", restart: false)
                    .GetAwaiter().GetResult();
            }
            catch (InvalidOperationException ex) when (
                ex.Message.Contains("no second elevation", StringComparison.OrdinalIgnoreCase))
            {
                extraElevationRefused = true;
            }
            if (!extraElevationRefused)
                throw new InvalidOperationException("PresentMon stop requested a second elevation.");
            VerifyAbsentPresentMonRecovery();
            using var events = new GameProcessEvents("cmd.exe");
            var starts = new ConcurrentQueue<int>();
            var exits = new ConcurrentQueue<int>();
            events.Started += starts.Enqueue;
            events.Exited += exits.Enqueue;
            var subscribed = events.TryStartNotifications(out var issue);
            using var child = Process.Start(new ProcessStartInfo(
                "cmd.exe", "/D /C ping -n 4 127.0.0.1 >NUL")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            }) ?? throw new InvalidOperationException("Could not start Windows child fixture.");
            var pid = child.Id;
            if (!events.Track(pid))
                throw new InvalidOperationException("Could not attach process-exit notification.");
            if (!child.WaitForExit(15000))
            {
                child.Kill(entireProcessTree: true);
                throw new TimeoutException("Windows child fixture did not exit.");
            }
            if (!SpinWait.SpinUntil(() => exits.Contains(pid),
                    TimeSpan.FromSeconds(8)))
                throw new InvalidOperationException("Windows process exit notification was missed.");
            if (subscribed && !SpinWait.SpinUntil(() => starts.Contains(pid),
                    TimeSpan.FromSeconds(10)))
                throw new InvalidOperationException("WMI process-start notification was missed.");
            Console.WriteLine("PASS Windows process-exit event" +
                (subscribed ? " and WMI start trace" :
                    " (WMI service unavailable; 10-second fallback applies: " + issue + ")"));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL Windows game process notifications: " + ex);
            return 5;
        }
    }

    // A game-exited PresentMon must never keep RESTORE locked just because
    // the controller record or observer event remains in RESULTS. Preserve
    // original CSV evidence and refuse to modify any source-owner files.
    private static void VerifyAbsentPresentMonRecovery()
    {
        var processes = Process.GetProcessesByName("PresentMon");
        try
        {
            if (processes.Length != 0)
                throw new InvalidOperationException(
                    "PresentMon recovery smoke requires no active writer.");
        }
        finally { foreach (var process in processes) process.Dispose(); }

        var root = Path.Combine(Path.GetTempPath(), "GCO-stop-test-" +
            Guid.NewGuid().ToString("N"));
        var id = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(root, "RESULTS", "GCO-Capture-" + id, "PresentMon");
        var csv = Path.Combine(directory, "PresentMon.csv");
        var controller = Path.Combine(directory, "PresentMon-controller.json");
        var tracking = Path.Combine(root, "RESULTS", "GCO-current-PresentMon.txt");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(csv, "Application,CPUStartQPC\nCyberpunk2077.exe,12345678\n");
            var csvProof = File.ReadAllText(csv);

            // Stale fully formed controller: its old process and observer no
            // longer exist. The same tracked path must still be eligible for
            // collection when clearTracking=false.
            File.WriteAllText(tracking, csv);
            File.WriteAllText(controller, JsonSerializer.Serialize(new
            {
                ok = true, action = "restart", pid = int.MaxValue, sessionId = id
            }));
            var kept = PresentMonCaptureController.StopTrackedAsync(
                root, clearTracking: false).GetAwaiter().GetResult();
            if (!kept.Stopped || kept.Csv != csv || !File.Exists(tracking))
                throw new InvalidOperationException(
                    "Already-exited writer did not preserve Collect's CSV pointer.");

            // RESTORE retires only its stale pointer, never the original CSV.
            var stopped = PresentMonCaptureController.StopTrackedAsync(
                root).GetAwaiter().GetResult();
            if (!stopped.Stopped || stopped.Csv != csv || File.Exists(tracking))
                throw new InvalidOperationException(
                    "Already-exited writer kept RESTORE in a pending state.");

            // Missing or corrupt controller records also cannot hold recovery
            // pending when the operating system has no PresentMon process.
            foreach (var broken in new[] { "not-json", "" })
            {
                File.WriteAllText(tracking, csv);
                if (broken.Length == 0) File.Delete(controller);
                else File.WriteAllText(controller, broken);
                stopped = PresentMonCaptureController.StopTrackedAsync(
                    root).GetAwaiter().GetResult();
                if (!stopped.Stopped || File.Exists(tracking))
                    throw new InvalidOperationException(
                        "Missing/corrupt PresentMon controller blocked completed cleanup.");
            }

            // Invalid stale tracking metadata must clear ONLY after proving
            // no writer remains, without deleting any preserved frame data.
            File.WriteAllText(tracking, Path.Combine(root, "outside", "PresentMon.csv"));
            stopped = PresentMonCaptureController.StopTrackedAsync(
                root).GetAwaiter().GetResult();
            if (!stopped.Stopped || File.Exists(tracking) ||
                File.ReadAllText(csv) != csvProof)
                throw new InvalidOperationException(
                    "Stale PresentMon tracking either blocked RESTORE or damaged the CSV.");
            Console.WriteLine("PASS stopped PresentMon recovers Collect/RESTORE after stale PID, missing or invalid controller, and bad tracking without losing CSV");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // Functional packaged WPF smoke only. The owner approves appearance.
    // Legacy command-line aliases intentionally run the same functional checks.
    private static int VerifyWpfUi()
    {
        try
        {
            var app = new System.Windows.Application
            {
                ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
            };

            // Missing, incomplete, stale and corrupt derived reports must
            // never unlock CONTINUE, even when F11 captures are sealed.
            var reportFixtureRoot = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "GCO-Report-Gate-" + Guid.NewGuid().ToString("N"));
            const string reportFixtureSession = "0123456789abcdef0123456789abcdef";
            try
            {
                var html = GcoProfilerReportService.ReportFile(reportFixtureRoot,
                    reportFixtureSession);
                var json = System.IO.Path.Combine(
                    System.IO.Path.GetDirectoryName(html)!,
                    GcoProfilerReportService.JsonFile);
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Missing report unlocked CONTINUE.");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(html)!);
                System.IO.File.WriteAllText(html, "<html>ready</html>");
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("HTML-only report unlocked CONTINUE.");
                System.IO.File.WriteAllText(json, "{\"sessionId\":\"another-session\"}");
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Wrong-session report unlocked CONTINUE.");
                var reportFixture = new
                {
                    schemaVersion = GcoProfilerReportService.CurrentSchemaVersion,
                    sessionId = reportFixtureSession,
                    frameEvidence = new { provider = "NOT_CAPTURED" },
                    presentMonFrameCount = 0,
                    cetReport = "CET_Report.html",
                    grspReport = "GRSP_Report.html",
                    grspNativeSummary = "GRSP_Summary.json",
                    digest = new { },
                    spikeMarkers = Array.Empty<object>(),
                    timeline = Array.Empty<object>()
                };
                File.WriteAllText(json, JsonSerializer.Serialize(new
                {
                    reportFixture.schemaVersion,
                    reportFixture.sessionId,
                    reportFixture.frameEvidence,
                    reportFixture.presentMonFrameCount,
                    reportFixture.cetReport,
                    reportFixture.grspReport,
                    reportFixture.grspNativeSummary,
                    reportFixture.digest,
                    reportFixture.spikeMarkers,
                    reportFixture.timeline
                }));
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Missing report links unlocked CONTINUE.");
                foreach (var link in new[] { reportFixture.cetReport, reportFixture.grspReport, reportFixture.grspNativeSummary })
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(html)!, link), "fixture");
                if (!MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Current v2 report did not unlock CONTINUE.");
                var partial = reportFixture with { grspReport = (string)null! };
                File.WriteAllText(json, JsonSerializer.Serialize(new
                {
                    partial.schemaVersion, partial.sessionId, partial.frameEvidence,
                    partial.presentMonFrameCount, partial.cetReport, partial.grspReport,
                    partial.grspNativeSummary, partial.digest, partial.spikeMarkers, partial.timeline,
                    warnings = new[] { "GRSP_Report.html unavailable." }
                }));
                if (!MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Explicit partial report failed admission.");
                var chronology = Path.Combine(Path.GetDirectoryName(html)!, GcoPresentMonFrameEvidence.ContractFile);
                File.WriteAllText(chronology, "verified fixture");
                File.WriteAllText(json, JsonSerializer.Serialize(new
                {
                    reportFixture.schemaVersion, reportFixture.sessionId,
                    reportFixture.cetReport, reportFixture.grspReport, reportFixture.grspNativeSummary,
                    reportFixture.digest, reportFixture.spikeMarkers, reportFixture.timeline,
                    presentMonFrameCount = 2,
                    frameEvidence = new { provider = "PRESENTMON_2_6", retainedFrameCount = 2,
                        chronologyFile = Path.GetFileName(chronology),
                        chronologySha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(chronology))) }
                }));
                if (!MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Matching chronology failed report admission.");
                File.AppendAllText(chronology, "changed");
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Changed chronology unlocked CONTINUE.");
                File.WriteAllText(json, JsonSerializer.Serialize(new
                {
                    schemaVersion = "gco.profiler.report.v1",
                    reportFixture.sessionId,
                    reportFixture.frameEvidence,
                    reportFixture.presentMonFrameCount,
                    reportFixture.cetReport,
                    reportFixture.grspReport,
                    reportFixture.grspNativeSummary,
                    reportFixture.digest,
                    reportFixture.spikeMarkers,
                    reportFixture.timeline
                }));
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Legacy v1 report unlocked CONTINUE.");
                File.WriteAllText(json, "{broken");
                if (MainWindow.HasCompletedProfilerReport(reportFixtureRoot, reportFixtureSession))
                    throw new InvalidOperationException("Corrupt report unlocked CONTINUE.");
            }
            finally
            {
                if (System.IO.Directory.Exists(reportFixtureRoot))
                    System.IO.Directory.Delete(reportFixtureRoot, recursive: true);
            }

            // Exercise the same admission gate used by the real click handler.
            // A second queued click cannot start analysis even before any I/O.
            var uiRegression = new MainWindow { WpfVerificationMode = true };
            uiRegression.AnalyzeButton.IsEnabled = true;
            if (!uiRegression.TryBeginAnalysis() ||
                uiRegression.AnalyzeButton.IsEnabled ||
                uiRegression.GenerateButton.IsEnabled ||
                uiRegression.TryBeginAnalysis())
                throw new InvalidOperationException("Analyze did not lock on the first click.");
            // Even a stale refresh must not bypass the single-flight guard.
            uiRegression.AnalyzeButton.IsEnabled = true;
            if (uiRegression.TryBeginAnalysis())
                throw new InvalidOperationException("Duplicate Analyze admission after refresh.");

            Console.WriteLine("PASS Analyze first-click single-flight");

            // Four native vector indicators use the same source preflight
            // as installation admission; no independently parsed versions.
            var frameworkIcons = new[]
            {
                (Good: uiRegression.CetFrameworkSuccessIcon, Bad: uiRegression.CetFrameworkFailureIcon,
                    Text: uiRegression.CetFrameworkLabel, Name: "CET"),
                (Good: uiRegression.ZeroEngineFrameworkSuccessIcon, Bad: uiRegression.ZeroEngineFrameworkFailureIcon,
                    Text: uiRegression.ZeroEngineFrameworkLabel, Name: "0-Engine"),
                (Good: uiRegression.Red4extFrameworkSuccessIcon, Bad: uiRegression.Red4extFrameworkFailureIcon,
                    Text: uiRegression.Red4extFrameworkLabel, Name: "RED4ext"),
                (Good: uiRegression.RedscriptFrameworkSuccessIcon, Bad: uiRegression.RedscriptFrameworkFailureIcon,
                    Text: uiRegression.RedscriptFrameworkLabel, Name: "redscript")
            };
            void AssertFrameworkIcons(params bool?[] values)
            {
                for (var k = 0; k < frameworkIcons.Length; k++)
                {
                    var item = frameworkIcons[k];
                    var success = item.Good.Visibility == System.Windows.Visibility.Visible;
                    var failure = item.Bad.Visibility == System.Windows.Visibility.Visible;
                    if (success != (values[k] == true) || failure != (values[k] == false) ||
                        !item.Text.Text.StartsWith(item.Name, StringComparison.Ordinal))
                        throw new InvalidOperationException(
                            $"Incorrect {item.Name} status: expected={values[k]}, " +
                            $"success={success}, failure={failure}, text={item.Text.Text}");
                }
            }

            static GTotalOptimizer.Core.FrameworkEvidence Evidence(
                string? version, bool present = true) => new(present, version);
            uiRegression.SetFrameworkStatuses(null);
            AssertFrameworkIcons(null, null, null, null);
            var passing = GTotalOptimizer.Core.FrameworkPreflight.Evaluate(new(
                Evidence("2.3.1"), Evidence("1.37.1"), Evidence(null),
                Evidence("1.30.0"), Evidence("0.5.31")));
            uiRegression.SetFrameworkStatuses(passing);
            AssertFrameworkIcons(true, true, true, true);
            var failing = GTotalOptimizer.Core.FrameworkPreflight.Evaluate(new(
                Evidence("2.5"), Evidence("1.38.1"), Evidence(null, false),
                Evidence("1.30.0"), Evidence("0.5.32")));
            uiRegression.SetFrameworkStatuses(failing);
            AssertFrameworkIcons(false, false, true, false);
            if (failing.Ready ||
                !uiRegression.CetFrameworkLabel.Text.Contains("1.37.1") ||
                !uiRegression.RedscriptFrameworkLabel.Text.Contains("0.5.31") ||
                !uiRegression.ZeroEngineFrameworkLabel.Text.Contains("MISSING"))
                throw new InvalidOperationException(
                    "Framework icons misrepresent required/found versions or admission");
            uiRegression.SetFrameworkStatuses(
                GTotalOptimizer.Core.FrameworkPreflightResult.FromVerifiedInstalledBaseline());
            AssertFrameworkIcons(true, true, true, true);
            uiRegression.SetFrameworkStatuses(null);

            // DONE is an exit after either confirmed publication or
            // completed analysis with zero safe work, not a way to dismiss
            // unverified source failures.
            if (!GTotalOptimizer.App.MainWindow.ShouldShowDone(false, true, false, false) ||
                !GTotalOptimizer.App.MainWindow.ShouldShowDone(true, true, true, false) ||
                GTotalOptimizer.App.MainWindow.ShouldShowDone(false, true, true, false) ||
                GTotalOptimizer.App.MainWindow.ShouldShowDone(false, false, false, false) ||
                GTotalOptimizer.App.MainWindow.ShouldShowDone(false, true, false, true))
                throw new InvalidOperationException(
                    "DONE eligibility must require completed no-work analysis or published ZIP.");
            uiRegression.ResultsPage.Visibility = System.Windows.Visibility.Visible;
            uiRegression.CapturePage.Visibility = System.Windows.Visibility.Collapsed;
            string prior = uiRegression.ResultsStatusText.Text;
            long activity = uiRegression.BeginConsoleActivity("Analyzing");
            uiRegression.AdvanceConsoleActivity();
            uiRegression.EndConsoleActivity(activity);
            if (uiRegression.ResultsStatusText.Text != prior)
                throw new InvalidOperationException("Analysis activity lost prior status.");
            // A completed error can arrive while another async cleanup
            // awaits and a timer tick is still possible. Never let the
            // final dots erase the meaningful outcome.
            long failedActivity = uiRegression.BeginConsoleActivity("Analyzing");
            uiRegression.SetResultsConsoleStatus("Cannot analyze: source unavailable.");
            uiRegression.AdvanceConsoleActivity();
            uiRegression.EndConsoleActivity(failedActivity);
            if (uiRegression.ResultsStatusText.Text != "Cannot analyze: source unavailable.")
                throw new InvalidOperationException(
                    "Activity tick erased an actual Analyze failure message.");


            Console.WriteLine("PASS report admission, framework status, DONE eligibility and error preservation");

            static void DrainDispatcher()
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                    new Action(() => frame.Continue = false));
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }

            var shown = new MainWindow
            {
                WpfVerificationMode = true,
                ShowActivated = false,
                ShowInTaskbar = false,
                Left = 80,
                Top = 80
            };
            try
            {
                shown.Show();
                DrainDispatcher();
                DrainDispatcher();
                // Exercise the real system-command handlers on the shown
                // HWND; do not substitute a separate custom resize mechanism.
                shown.GcoMaximizeButton.RaiseEvent(new System.Windows.RoutedEventArgs(
                    System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                DrainDispatcher();
                DrainDispatcher();
                if (shown.WindowState != System.Windows.WindowState.Maximized)
                    throw new InvalidOperationException("Custom caption maximize command failed");
                shown.GcoMaximizeButton.RaiseEvent(new System.Windows.RoutedEventArgs(
                    System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                DrainDispatcher();
                DrainDispatcher();
                if (shown.WindowState != System.Windows.WindowState.Normal)
                    throw new InvalidOperationException("Custom caption restore command failed");
            }
            finally
            {
                shown.Close();
                DrainDispatcher();
            }

            // Exercise actual source selector handlers in the packaged WPF
            // app, not an assertion about coordinates or cosmetic text.
            var sourceShell = new MainWindow
            {
                WpfVerificationMode = true,
                ShowActivated = false,
                ShowInTaskbar = false
            };
            try
            {
                sourceShell.Show();
                DrainDispatcher();
                sourceShell.Mo2PathBox.Text = "";
                sourceShell.Mo2SourceButton.RaiseEvent(new System.Windows.RoutedEventArgs(
                    System.Windows.Controls.Button.ClickEvent));
                DrainDispatcher();
                if (sourceShell.Mo2SourceContents.Visibility != System.Windows.Visibility.Visible ||
                    sourceShell.GameRootContents.Visibility != System.Windows.Visibility.Collapsed ||
                    sourceShell.InstallButton.IsEnabled || sourceShell.LaunchButton.IsEnabled ||
                    sourceShell.CollectButton.IsEnabled || sourceShell.ContinueButton.IsEnabled ||
                    Mo2FeatureGate.Enabled)
                    throw new InvalidOperationException("MO2 test source mode exposed Direct or unverified profiler actions.");
                sourceShell.SetHotscenesOptionVisible(false);
                if (sourceShell.HotscenesEnglishOnlyCheckBox.Visibility != System.Windows.Visibility.Collapsed ||
                    sourceShell.HotscenesEnglishOnlyDescription.Visibility != System.Windows.Visibility.Collapsed ||
                    sourceShell.HotscenesEnglishOnlyCheckBox.IsEnabled ||
                    sourceShell.HotscenesEnglishOnlyCheckBox.IsChecked != false)
                    throw new InvalidOperationException("Absent Hotscenes choice and description must be collapsed, disabled and unchecked.");
                sourceShell.SetHotscenesOptionVisible(true);
                if (sourceShell.HotscenesEnglishOnlyCheckBox.Visibility != System.Windows.Visibility.Visible ||
                    sourceShell.HotscenesEnglishOnlyDescription.Visibility != System.Windows.Visibility.Visible ||
                    !sourceShell.HotscenesEnglishOnlyCheckBox.IsEnabled ||
                    sourceShell.HotscenesEnglishOnlyCheckBox.IsChecked != false)
                    throw new InvalidOperationException("Detected Hotscenes choice must be visible, enabled and unchecked.");
                sourceShell.HotscenesEnglishOnlyCheckBox.IsChecked = true;
                sourceShell.SetHotscenesOptionVisible(false);
                if (sourceShell.HotscenesEnglishOnlyCheckBox.IsChecked != false ||
                    sourceShell.HotscenesEnglishOnlyCheckBox.IsEnabled ||
                    sourceShell.HotscenesEnglishOnlyCheckBox.Visibility != System.Windows.Visibility.Collapsed ||
                    sourceShell.HotscenesEnglishOnlyDescription.Visibility != System.Windows.Visibility.Collapsed)
                    throw new InvalidOperationException("Removed Hotscenes owner retained an opt-in or visible row.");
                sourceShell.SetHotscenesOptionVisible(false);
                sourceShell.DirectSourceButton.RaiseEvent(new System.Windows.RoutedEventArgs(
                    System.Windows.Controls.Button.ClickEvent));
                DrainDispatcher();
                if (sourceShell.GameRootContents.Visibility != System.Windows.Visibility.Visible ||
                    sourceShell.Mo2SourceContents.Visibility != System.Windows.Visibility.Collapsed)
                    throw new InvalidOperationException("Could not return to the original Direct source panel.");
                Console.WriteLine("PASS packaged MO2 source selector, gated profiling and Direct mode return");
            }
            finally
            {
                sourceShell.Close();
                DrainDispatcher();
            }

            // Exercise the actual START-to-tray WPF unload while NO game
            // process was launched. Waiting for Cyberpunk here would be a
            // regression: this packaged test has no Cyberpunk executable.
            var handoff = new MainWindow
            {
                WpfVerificationMode = true,
                ShowActivated = false,
                ShowInTaskbar = false
            };
            handoff.Show();
            DrainDispatcher();
            if (!handoff.HibernateAfterLaunch() || handoff.IsVisible)
                throw new InvalidOperationException(
                    "Successful START must close the visible WPF window immediately, without a Cyberpunk PID.");
            DrainDispatcher();
            Console.WriteLine("PASS START capture handoff unloads WPF before Cyberpunk is observed");

            // The display estimate is distinct from confirmed completion:
            // simulate slow and fast checkpoint intervals on different PCs.
            // No fixed runtime is asserted; only monotonic, bounded behavior.
            var smooth = new CheckpointProgressSmoother();
            smooth.Start(5);
            var initialEstimate = smooth.Advance(2.0);
            var slowerEstimate = smooth.Advance(6.0);
            if (initialEstimate <= 0 || slowerEstimate <= initialEstimate ||
                slowerEstimate >= 100)
                throw new InvalidOperationException(
                    "Progress estimator failed to advance within the first real stage.");
            smooth.Confirm(1, 5, 7.0);
            var firstCheckpoint = smooth.Advance(7.1);
            smooth.Confirm(2, 5, 8.0); // next checkpoint arrives much faster
            var afterFastCheckpoint = smooth.Advance(8.1);
            smooth.Confirm(5, 5, 9.0); // all stages verified; work may still publish
            var waitingForPublish = smooth.Advance(25.0);
            if (firstCheckpoint < slowerEstimate ||
                afterFastCheckpoint < firstCheckpoint ||
                waitingForPublish < afterFastCheckpoint ||
                waitingForPublish > CheckpointProgressSmoother.EstimatedCeiling ||
                waitingForPublish >= 100)
                throw new InvalidOperationException(
                    "Progress estimator regressed or claimed unverified completion.");
            smooth.Stop();
            var stoppedValue = smooth.Advance(300);
            if (stoppedValue != waitingForPublish)
                throw new InvalidOperationException(
                    "Stopped progress estimator continued advancing after work ended.");
            smooth.Start(10);
            if (smooth.Value != 0 || smooth.Advance(1.0) <= 0)
                throw new InvalidOperationException(
                    "New progress operation did not reset the prior estimate.");

            Console.WriteLine("PASS packaged WPF functional contracts");
            app.Shutdown();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL packaged WPF functional smoke: " + ex);
            return 4;
        }
    }

}
