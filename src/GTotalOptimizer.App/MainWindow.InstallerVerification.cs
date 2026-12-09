using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using GTotalOptimizer.Core;

namespace GTotalOptimizer.App;

// Real packaged WPF contract, not a second installer or a simulated
// admission model. Expected transitions are the frozen v1.2.7 Direct
// workflow (471754d8): fresh -> install -> locked/recoverable -> restore.
// The only target-specific expectations are verified CP2.5 framework bytes.
// Never launch the game, load its plugins, or touch a user's installation.
public partial class MainWindow
{
    internal static int VerifyInstallerUi(string game)
    {
        try
        {
            var temp = Environment.GetEnvironmentVariable("RUNNER_TEMP");
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
                string.IsNullOrWhiteSpace(temp))
                throw new InvalidOperationException("Installer UI verification requires a disposable CI runner.");
            var work = Path.Combine(temp, "cp25-owner");
            if (!string.Equals(Path.GetFullPath(game), Path.Combine(work, "game-wpf"),
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(PortablePackagePaths.CurrentPackageRoot(), Path.Combine(work, "package-wpf"),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Installer UI fixture/package root mismatch.");
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.Startup += async (_, _) =>
            {
                int code = 0;
                try { await RunInstallerUiContractAsync(game); }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("FAIL CP25_WPF_INSTALLER: " + ex);
                    code = 9;
                }
                finally { app.Shutdown(code); }
            };
            return app.Run();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL CP25_WPF_INSTALLER setup: " + ex);
            return 9;
        }
    }

    private static async Task RunInstallerUiContractAsync(string game)
    {
        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        static void Check(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException(detail);
        }
        var original = Path.Combine(game, "bin/x64/plugins/cyber_engine_tweaks.asi");
        var compiler = Path.Combine(game, "engine/tools/scc_lib.dll");
        var host = Path.Combine(game, "bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine");
        var grsp = Path.Combine(game, "red4ext/plugins/G-REDscript-Profiler.dll");
        var sentinel = Path.Combine(game, "bin/x64/plugins/cyber_engine_tweaks/mods/Example/init.lua");
        Directory.CreateDirectory(Path.GetDirectoryName(sentinel)!);
        File.WriteAllText(sentinel, "registerForEvent('onInit', function() end)");
        var red4 = Path.Combine(game, "red4ext/RED4ext.dll");
        var red4Hash = Hash(red4);
        var red4Version = FileVersionInfo.GetVersionInfo(red4);
        var expectedRed4 = red4Version.ProductVersion?.Contains("1.31.1", StringComparison.Ordinal) == true ||
            red4Version.FileVersion?.Contains("1.31.1", StringComparison.Ordinal) == true ? "1.31.1" : "1.31.0";
        var originalHash = Hash(original);
        var compilerHash = Hash(compiler);
        var sentinelHash = Hash(sentinel);
        var hostFiles = Directory.EnumerateFiles(host, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(host, path), Hash, StringComparer.OrdinalIgnoreCase);
        var previousGame = UserSettings.ReadGameRoot();
        MainWindow? window = null;
        var clock = Stopwatch.StartNew();

        async Task<MainWindow> OpenAsync()
        {
            var opened = new MainWindow
            {
                WpfVerificationMode = true, ShowActivated = false,
                ShowInTaskbar = false, Left = 80, Top = 80
            };
            // Suppress unrelated OS process monitoring/animation only; the
            // real WPF Loaded state and actual refresh/owner calls are used.
            opened.pathUpdate = true;
            opened.GamePathBox.Text = game;
            opened.pathUpdate = false;
            opened.Show();
            window = opened;
            await opened.Dispatcher.InvokeAsync(() => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(opened.IsLoaded, "Actual WPF window did not load");
            await opened.RefreshSourceAsync();
            return opened;
        }
        string Detail(MainWindow w) =>
            $"install={w.InstallButton.Content}/{w.InstallButton.IsEnabled}; start={w.LaunchButton.IsEnabled}; " +
            $"collect={w.CollectButton.IsEnabled}; continue={w.ContinueButton.IsEnabled}; " +
            $"pathLocked={w.GamePathBox.IsReadOnly}; status={w.StatusText.Text}; " +
            $"CET={w.CetStatusText.Text}; GRSP={w.RedStatusText.Text}; " +
            $"frameworks={w.CetFrameworkLabel.Text}, {w.ZeroEngineFrameworkLabel.Text}, " +
            $"{w.Red4extFrameworkLabel.Text}, {w.RedscriptFrameworkLabel.Text}; elapsed={clock.Elapsed.TotalSeconds:F2}s";
        void State(MainWindow w, string phase, bool installed, bool allowInstall, bool allowStart)
        {
            Check(w.InstallButton.IsEnabled == allowInstall &&
                (string?)w.InstallButton.Content == (installed ? "RESTORE PROFILERS" : "INSTALL PROFILERS") &&
                w.LaunchButton.IsEnabled == allowStart &&
                !w.CollectButton.IsEnabled && !w.ContinueButton.IsEnabled &&
                w.GamePathBox.IsReadOnly == installed &&
                w.BrowseButton.IsEnabled == !installed &&
                w.CetStatusText.Text.EndsWith(installed ? "·  INSTALLED" : "·  NOT INSTALLED", StringComparison.Ordinal) &&
                w.RedStatusText.Text.EndsWith(installed ? "·  INSTALLED" : "·  NOT INSTALLED", StringComparison.Ordinal),
                phase + " " + Detail(w));
            Console.WriteLine("PASS WPF installer state " + phase + ": " + Detail(w));
        }
        void Frameworks(MainWindow w)
        {
            Check(w.CetFrameworkSuccessIcon.Visibility == Visibility.Visible &&
                w.ZeroEngineFrameworkSuccessIcon.Visibility == Visibility.Visible &&
                w.Red4extFrameworkSuccessIcon.Visibility == Visibility.Visible &&
                w.RedscriptFrameworkSuccessIcon.Visibility == Visibility.Visible &&
                w.CetFrameworkLabel.Text == "CET 1.38.1" &&
                w.Red4extFrameworkLabel.Text == "RED4ext " + expectedRed4 &&
                w.RedscriptFrameworkLabel.Text == "redscript 0.5.32",
                "CP2.5 framework display " + Detail(w));
        }
        async Task ClickAsync(MainWindow w)
        {
            Check(w.InstallButton.IsEnabled, "Install/Restore action disabled: " + Detail(w));
            // Use the real XAML-bound routed event, including its async
            // finally/refresh and console cleanup; never call owners directly.
            w.InstallButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var timeout = Stopwatch.StartNew();
            while (w.busy || w.consoleActivities.Count != 0)
            {
                if (timeout.Elapsed > TimeSpan.FromSeconds(90))
                    throw new TimeoutException("Installer UI click did not finish: " + Detail(w));
                await Task.Delay(50);
            }
            await w.Dispatcher.InvokeAsync(() => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        void OriginalBytes(MainWindow w)
        {
            Check(!w.Workflow.HasRecoveryJournal && !File.Exists(grsp) &&
                Hash(original) == originalHash && Hash(sentinel) == sentinelHash &&
                Directory.EnumerateFiles(host, "*", SearchOption.AllDirectories).Count() == hostFiles.Count &&
                hostFiles.All(entry => File.Exists(Path.Combine(host, entry.Key)) &&
                    Hash(Path.Combine(host, entry.Key)) == entry.Value),
                "Original owner/host files not restored: " + Detail(w));
        }
        try
        {
            var first = await OpenAsync();
            State(first, "fresh", false, true, false);
            Frameworks(first);

            // Exercise the real visible Page 2 visual tree. Measuring a
            // descendant while ResultsPage is collapsed cannot establish
            // layout: WPF suppresses invalidation/arrangement in that state.
            Check(first.FindName("ControllerStartEnabledCheckBox") is null &&
                  first.FindName("ControllerOptionRow") is null,
                "Obsolete controller startup option must not exist");
            var previousCaptureVisibility = first.CapturePage.Visibility;
            var previousFooterVisibility = first.CaptureFooterHost.Visibility;
            var previousResultsVisibility = first.ResultsPage.Visibility;
            try
            {
                first.CapturePage.Visibility = Visibility.Collapsed;
                first.CaptureFooterHost.Visibility = Visibility.Collapsed;
                first.ResultsPage.Visibility = Visibility.Visible;
                first.SetHotscenesOptionVisible(false);
                double MeasureCetOptions(string phase)
                {
                    first.UpdateLayout();
                    var panel = first.CetOptimizationPanel;
                    Check(panel.IsVisible && panel.IsMeasureValid && panel.IsArrangeValid &&
                          panel.ActualWidth > 0 && panel.ActualHeight > 0,
                        "CET options test requires a realized visible panel: " + phase);
                    Console.WriteLine($"CET options {phase}: panel={panel.ActualWidth:F1}x{panel.ActualHeight:F1}; " +
                        $"hotscenes={first.HotscenesOptionRow.ActualHeight:F1}");
                    return panel.ActualHeight;
                }
                var emptyHeight = MeasureCetOptions("hidden");
                first.SetHotscenesOptionVisible(true);
                var hotscenesHeight = MeasureCetOptions("Hotscenes");
                Check(hotscenesHeight > emptyHeight && first.HotscenesOptionRow.ActualHeight > 0 &&
                      first.HotscenesEnglishOnlyDescription.ActualWidth > 0,
                    "Hotscenes option must expand the adaptive CET panel");
                // Real Page 2 completion state, not just empty placeholder
                // reports. Test both supported window sizes and scroll
                // independence without invoking an actual generation.
                var oldCetText = first.CetReportText.Text;
                var oldRedText = first.RedReportText.Text;
                var oldConsoleText = first.ResultsStatusText.Text;
                var oldDoneVisibility = first.CloseAfterGenerationButton.Visibility;
                var oldNoticeVisibility = first.GeneratedPassNotice.Visibility;
                var oldWidth = first.Width;
                var oldHeight = first.Height;
                try
                {
                    first.CetReportText.Text =
                        "Source mods: 110 | Source files: 2151 | Callback families: 478 | Generic candidates: 49 | Source-ready files: 149 | Semantic rules: 56\n" +
                        "Already optimized: 20 | Other issues: 0\nMods with optimizations: 98";
                    first.RedReportText.Text =
                        "Source mods: 128 | Source files: 2273 | Callback families: 48 | Generic candidates: 141 | Semantic rules: 40\n" +
                        "Already optimized: 15 | Source refusals: 3\nMods with optimizations: 115";
                    first.ResultsStatusText.Text =
                        "ZIP generated. CET: 141 transforms | REDscript: 163 edits. | G-Controller included (automatic dormancy).\n" +
                        "in GCO folder /generated_optimizations/pass-fixture/G-Cyberpunk2077_Optimization_Pass_0001.zip\n" +
                        "Not applied: CET 0 entries | REDscript 3 rule families (3 source refusals).";
                    first.GeneratedPassNotice.Visibility = Visibility.Visible;
                    first.CloseAfterGenerationButton.Visibility = Visibility.Visible;
                    double Top(System.Windows.FrameworkElement element) =>
                        element.TranslatePoint(new System.Windows.Point(0, 0), first.ResultsPage).Y;
                    foreach (var size in new[] { (Width: 1280.0, Height: 760.0),
                                                (Width: first.MinWidth, Height: first.MinHeight) })
                    {
                        first.Width = size.Width;
                        first.Height = size.Height;
                        first.ResultsScrollViewer.ScrollToTop();
                        first.UpdateLayout();
                        var notice = first.GeneratedPassNotice;
                        var scroll = first.ResultsScrollViewer;
                        var footer = first.ResultsConsoleFooter;
                        var noticeTop = Top(notice);
                        var footerTop = Top(footer);
                        Check(first.CetOptimizationPanel.Margin.Top <= 20 &&
                              first.HotscenesOptionRow.ActualHeight > 0,
                            "Hotscenes setting must fit its adaptive CET row");
                        Check(notice.IsVisible && notice.ActualHeight > 0 &&
                              noticeTop >= Top(scroll) + scroll.ActualHeight - 1.0 &&
                              footerTop - (noticeTop + notice.ActualHeight) >= 12.0 &&
                              footerTop + footer.ActualHeight <= first.ResultsPage.ActualHeight + 1.0 &&
                              first.CloseAfterGenerationButton.ActualHeight > 0 &&
                              scroll.ViewportHeight > 0,
                            "Completion guidance/console/DONE overlap or leave the visible page");
                        scroll.ScrollToEnd();
                        first.UpdateLayout();
                        Check(Math.Abs(Top(notice) - noticeTop) < 1.0 &&
                              Math.Abs(Top(footer) - footerTop) < 1.0,
                            "Completion guidance or DONE moved when scrolling reports");
                        Console.WriteLine($"PASS WPF completed layout {size.Width}x{size.Height}: notice/console gap={footerTop - (noticeTop + notice.ActualHeight):F1}; viewport={scroll.ViewportHeight:F1}; extent={scroll.ExtentHeight:F1}");
                    }
                }
                finally
                {
                    first.CetReportText.Text = oldCetText;
                    first.RedReportText.Text = oldRedText;
                    first.ResultsStatusText.Text = oldConsoleText;
                    first.CloseAfterGenerationButton.Visibility = oldDoneVisibility;
                    first.GeneratedPassNotice.Visibility = oldNoticeVisibility;
                    first.Width = oldWidth;
                    first.Height = oldHeight;
                    first.ResultsScrollViewer.ScrollToTop();
                    first.UpdateLayout();
                }
                first.SetHotscenesOptionVisible(false);
                Check(Math.Abs(MeasureCetOptions("neither again") - emptyHeight) < 1.0,
                    "Hidden options must restore original panel height");
                Console.WriteLine("PASS WPF automatic controller has no startup option; Hotscenes and adaptive completion layout retained");
            }
            finally
            {
                first.SetHotscenesOptionVisible(false);
                first.ResultsPage.Visibility = previousResultsVisibility;
                first.CapturePage.Visibility = previousCaptureVisibility;
                first.CaptureFooterHost.Visibility = previousFooterVisibility;
                first.UpdateLayout();
            }

            // Reproduce the owner's live failure: green framework gates,
            // different unmanaged GRSP DLL plus two completed captures.
            // Foreign fixture bytes are never executed or removed by GCO.
            var foreignData = Path.Combine(game, "red4ext/plugins/G-REDscript-Profiler");
            var legacy = Path.Combine(game, "red4ext/plugins/redscript_profiler_alpha.dll");
            var foreignFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            File.WriteAllText(grsp, "foreign standalone profiler fixture (not executable)");
            foreignFiles.Add(grsp, Hash(grsp));
            for (var n = 1; n <= 2; n++)
            {
                var cap = Path.Combine(foreignData, "RESULTS", "Capture_000" + n + "_UNLABELED_1796177007418");
                Directory.CreateDirectory(cap);
                foreach (var item in new[] { "GRSP_Summary.csv", "GRSP_Status.txt", "GCO-F11-Complete.flag" })
                {
                    var path = Path.Combine(cap, item);
                    File.WriteAllText(path, item == "GCO-F11-Complete.flag" ? "F11_STOP" :
                        item == "GRSP_Status.txt" ? "COMPLETE" : "capture,rows");
                    foreignFiles.Add(path, Hash(path));
                }
            }
            async Task Blocked(string state, string expected, string label)
            {
                // Ensure a previous success message cannot mask the blocker.
                first.PinStatus("Restore complete. Original files restored.");
                await first.RefreshSourceAsync();
                Frameworks(first);
                Check(!first.InstallButton.IsEnabled && !first.LaunchButton.IsEnabled &&
                    !first.CollectButton.IsEnabled && !first.ContinueButton.IsEnabled &&
                    !first.Workflow.HasRecoveryJournal &&
                    first.liveState?.Grsp == state &&
                    first.RedStatusText.Text.EndsWith(label, StringComparison.Ordinal) &&
                    first.StatusText.Text.Contains("INSTALL BLOCKED", StringComparison.Ordinal) &&
                    first.StatusText.Text.Contains(expected, StringComparison.Ordinal),
                    "Silent/misleading owner conflict " + state + ": " + Detail(first));
                Check(foreignFiles.All(entry => File.Exists(entry.Key) && Hash(entry.Key) == entry.Value) &&
                    Hash(original) == originalHash, "Unmanaged installation bytes changed");
                Console.WriteLine("PASS WPF installer blocker " + state + ": " + Detail(first));
            }
            await Blocked("INSTALLED_OTHER_VERSION", "existing unmanaged profiler", "CONFLICT");
            // Simulate the user's manual backup, not an installer cleanup.
            File.Delete(grsp);
            foreignFiles.Remove(grsp);
            await Blocked("STALE_DATA", "leftover data", "LEFTOVER DATA");
            Directory.Delete(foreignData, recursive: true);
            foreignFiles.Clear();
            File.WriteAllText(legacy, "legacy profiler fixture");
            foreignFiles.Add(legacy, Hash(legacy));
            await Blocked("LEGACY_GRSP_PRESENT", "legacy redscript_profiler_alpha.dll", "CONFLICT");
            File.Delete(legacy);
            foreignFiles.Clear();
            // The refresh event explicitly clears prior console pins.
            first.ClearStatusPin();
            await first.RefreshSourceAsync();
            State(first, "owner conflicts removed", false, true, false);
            Frameworks(first);

            File.Move(compiler, compiler + ".withheld");
            try
            {
                await first.RefreshSourceAsync();
                State(first, "missing compiler refuses fresh install", false, false, false);
                Check(first.RedscriptFrameworkFailureIcon.Visibility == Visibility.Visible,
                    "Missing compiler did not update framework indicator");
                OriginalBytes(first);
            }
            finally { File.Move(compiler + ".withheld", compiler); }
            await first.RefreshSourceAsync();
            State(first, "compiler restored", false, true, false);
            Frameworks(first);

            await ClickAsync(first);
            State(first, "installed", true, true, true);
            Frameworks(first);
            Check(first.Workflow.HasRecoveryJournal && Hash(original) != originalHash &&
                File.Exists(grsp), "UI success without actual owner install");
            await first.RefreshSourceAsync();
            State(first, "installed refresh", true, true, true);
            Frameworks(first);

            // The actual closed-game refresh must reset owner data and
            // not merely repaint the START button. Exercise a pending frame
            // dispatch, lost pointer, and writer-exited/observer-live race
            // using a session-scoped Windows event, without launching a game.
            var interruptedId = first.Workflow.BeginCaptureAttempt(game);
            var interruptedFolder = CollectedCaptureStore.SessionFolder(first.packageRoot, interruptedId);
            var csv = PresentMonLifecyclePolicy.NewSessionCsv(first.packageRoot, interruptedId);
            Directory.CreateDirectory(Path.GetDirectoryName(csv)!);
            var proofPath = Path.Combine(Path.GetDirectoryName(csv)!, "PresentMon-controller.json");
            var tracking = Path.Combine(first.packageRoot, "RESULTS", "GCO-current-PresentMon.txt");
            File.WriteAllText(tracking, csv);
            File.WriteAllText(proofPath, System.Text.Json.JsonSerializer.Serialize(new
                { ok = false, pending = true, sessionId = interruptedId }));
            var unsettled = await PresentMonCaptureController.StopTrackedAsync(first.packageRoot);
            Check(!unsettled.Stopped && File.Exists(tracking),
                "Pending controller incorrectly admitted as reset");
            File.WriteAllText(proofPath, System.Text.Json.JsonSerializer.Serialize(new
                { ok = true, action = "restart", pid = int.MaxValue, observerPid = int.MaxValue,
                    sessionId = interruptedId }));
            File.Delete(tracking); // recover the exact bound attempt, not a foreign writer
            Task<(string? Csv, bool Stopped, string? Error)> stopping;
            using (var observer = new System.Threading.EventWaitHandle(false,
                System.Threading.EventResetMode.ManualReset, @"Local\GCO_PM_Stop_" + interruptedId))
            {
                stopping = PresentMonCaptureController.StopTrackedAsync(first.packageRoot);
                await Task.Delay(75);
                Check(!stopping.IsCompleted && observer.WaitOne(0),
                    "Writer absence bypassed live observer or lost-pointer reset");
            }
            var stopped = await stopping;
            Check(stopped.Stopped && stopped.Csv == csv, "Observer settlement not verified");
            await first.RefreshSourceAsync();
            State(first, "interrupted capture fully reset", true, true, true);
            Check(first.StatusText.Text.Contains("NO CET capture", StringComparison.Ordinal) &&
                first.StatusText.Text.Contains("NO REDscript capture", StringComparison.Ordinal) &&
                first.StatusText.Text.Contains("START CYBERPUNK", StringComparison.Ordinal) &&
                first.StatusText.Text.Contains("RESTORE PROFILERS", StringComparison.Ordinal) &&
                first.StatusText.Text.Contains("without GCO", StringComparison.Ordinal),
                "Closed empty capture omitted actionable guidance: " + Detail(first));
            var mo2Guidance = UserFacingConsoleText.ResetCaptureGuidance((false, false), mo2: true);
            Check(mo2Guidance.Contains("without GCO", StringComparison.Ordinal) &&
                mo2Guidance.Contains("same MO2 instance/profile", StringComparison.Ordinal),
                "MO2 empty-capture guidance omitted baseline context");
            foreach (var partial in new[] { (true, false), (false, true) })
            {
                var guidance = UserFacingConsoleText.ResetCaptureGuidance(partial);
                Check(guidance.Contains(partial.Item1 ? "CET captured" : "NO CET capture", StringComparison.Ordinal) &&
                    guidance.Contains(partial.Item2 ? "REDscript captured" : "NO REDscript capture", StringComparison.Ordinal) &&
                    !guidance.Contains("without GCO", StringComparison.Ordinal),
                    "Partial capture guidance misreported previous evidence");
            }
            void CheckReset(MainWindow w)
            {
                Check(!w.Workflow.HasCaptureAttempt(game), "Capture journal still active after reset");
                // Resolve before deletion: SessionFolder otherwise falls back
                // to the legacy ID path and cannot prove the dated folder gone.
                Check(!Directory.Exists(interruptedFolder), "Original capture folder remains after reset");
                Check(w.savedCapture is null, "WPF retained a capture index after retirement");
                Check(w.observedGamePid is null && w.gcoLaunchedGamePid is null &&
                    !w.gcoLaunchInProgress && !w.pendingExternalGameStart &&
                    w.pendingExternalGamePid is null && !w.pendingGameExitRefresh &&
                    w.launchProcessGuardUntilUtc == DateTime.MinValue,
                    "WPF retained transient launch state after reset");
                Check(!File.Exists(tracking), "PresentMon tracking pointer remains after reset");
                Check(w.Workflow.HasRecoveryJournal && w.liveState?.BothInstalled == true,
                    "Reset lost verified profiler installation");
            }
            CheckReset(first);
            await first.RefreshSourceAsync();
            CheckReset(first);
            Console.WriteLine("PASS WPF closed incomplete capture, pending controller and lost-pointer observer reset");

            first.Close();
            window = null;
            var reopened = await OpenAsync();
            State(reopened, "reopened owned session", true, true, true);
            CheckReset(reopened);
            Frameworks(reopened);
            File.Move(compiler, compiler + ".withheld");
            try
            {
                await reopened.RefreshSourceAsync();
                State(reopened, "damaged framework keeps RESTORE available", true, true, false);
                await ClickAsync(reopened);
                State(reopened, "restored despite missing compiler", false, false, false);
                OriginalBytes(reopened);
            }
            finally { File.Move(compiler + ".withheld", compiler); }
            await reopened.RefreshSourceAsync();
            State(reopened, "ready to reinstall", false, true, false);
            Frameworks(reopened);
            await ClickAsync(reopened);
            State(reopened, "reinstalled", true, true, true);
            await ClickAsync(reopened);
            State(reopened, "final restore", false, true, false);
            Frameworks(reopened);
            OriginalBytes(reopened);
            Check(Hash(compiler) == compilerHash && Hash(red4) == red4Hash, "Framework bytes changed");
            Console.WriteLine("PASS CP25_WPF_INSTALLER actual click, refresh, reopen, recovery and repeat installation; no game launched");
        }
        finally
        {
            try
            {
                if (window is not null)
                {
                    if (window.Workflow.RestoreActionAvailable(game))
                    {
                        var restored = await window.Workflow.RestoreOwnedAsync(game);
                        Check(restored.RestoreVerified, "Disposable UI fixture recovery failed: " + restored.Detail);
                    }
                    window.Close();
                }
            }
            finally { UserSettings.WriteGameRoot(previousGame); }
        }
    }
}
