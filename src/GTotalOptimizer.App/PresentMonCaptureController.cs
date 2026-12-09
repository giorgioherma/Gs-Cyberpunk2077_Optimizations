using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using GTotalOptimizer.Core;

namespace GTotalOptimizer.App;

// Elevated helper lives in the SAME shipped WinExe as GCO. A single UAC approval
// authorizes owned session start or graceful stop, without a hotkey handler.
internal static class PresentMonCaptureController
{
    public const string CliSwitch = "--presentmon-control";
    private const string ResultName = "PresentMon-controller.json";
    // Owner-approved visible recording indicator. The native observer
    // closes the PresentMon console after the actual game exit.
    private const bool ShowPresentMonDiagnosticConsole = true;
    private static string TrackingFile(string root) =>
        Path.Combine(root, "RESULTS", "GCO-current-PresentMon.txt");

    // A fresh 128-bit capture identity is also the control capability for
    // its elevated, native PresentMon observer. No polling or elevated .NET
    // process stays resident during gameplay.
    private static string ObserverEvent(string sessionId)
    {
        if (sessionId.Length != 32 || !sessionId.All(Uri.IsHexDigit))
            throw new InvalidDataException("Invalid PresentMon capture identity.");
        return @"Local\GCO_PM_Stop_" + sessionId;
    }

    private static bool ObserverReady(string sessionId)
    {
        try
        {
            using var control = EventWaitHandle.OpenExisting(ObserverEvent(sessionId));
            return true;
        }
        catch (WaitHandleCannotBeOpenedException) { return false; }
    }

    private static void RequestObserverStop(string sessionId)
    {
        using var stop = EventWaitHandle.OpenExisting(ObserverEvent(sessionId));
        if (!stop.Set())
            throw new InvalidOperationException("GCO PresentMon observer did not accept stop.");
    }

    public static string? ReadTrackedCsv(string root)
    {
        var tracking = TrackingFile(root);
        if (!File.Exists(tracking)) return null;
        return PresentMonLifecyclePolicy.ValidateOutputCsv(root, File.ReadAllText(tracking).Trim());
    }

    public static void ClearTrackedCsv(string root)
    {
        var tracking = TrackingFile(root);
        if (File.Exists(tracking)) File.Delete(tracking);
    }

    // The active package journal can recover the exact current flat frame
    // destination if its tracking pointer was lost during an interrupted run.
    // Never scan/stop an unrelated PresentMon session or another package.
    private static string? RecoverBoundFrameCsv(string root)
    {
        var workflow = new UnifiedProfilerWorkflow(root);
        var game = workflow.ReadRecoveryGameRoot();
        if (game is null || (!workflow.HasMo2CaptureAttempt && !workflow.HasCaptureAttempt(game)))
            return null;
        var id = workflow.ReadRecoverySessionId(game);
        if (id is null || !CollectedCaptureStore.UsesFlatLayout(root, id)) return null;
        var csv = PresentMonLifecyclePolicy.ValidateOutputCsv(root,
            Path.Combine(CollectedCaptureStore.SessionFolder(root, id), "PresentMon", "PresentMon.csv"));
        return File.Exists(Path.Combine(Path.GetDirectoryName(csv)!, ResultName)) || ObserverReady(id)
            ? csv : null;
    }

    private static string? BoundObserverSession(string root, string csv)
    {
        var workflow = new UnifiedProfilerWorkflow(root);
        var game = workflow.ReadRecoveryGameRoot();
        var id = game is null ? null : workflow.ReadRecoverySessionId(game);
        return id is not null && csv.StartsWith(
            Path.GetFullPath(CollectedCaptureStore.SessionFolder(root, id)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase) ? id : null;
    }

    // Writer absence alone is not observer quiescence. Never delete a CSV
    // or retire its pointer while the exact session's stop channel is live.
    private static bool NoPresentMonRunning()
    {
        var processes = Process.GetProcessesByName("PresentMon");
        try { return processes.Length == 0; }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static bool WriterPidRunning(int pid)
    {
        var processes = Process.GetProcessesByName("PresentMon");
        try { return processes.Any(process => process.Id == pid); }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    // Authoritative stop/cleanup used by Collect, Restore and failed launch.
    // Tracking is never a reason to keep a clean, already-exited capture
    // pending. While a writer exists, the native observer still owns its stop.
    public static async Task<(string? Csv, bool Stopped, string? Error)> StopTrackedAsync(
        string root, bool clearTracking = true)
    {
        string? tracked = null;
        try
        {
            tracked = ReadTrackedCsv(root) ?? RecoverBoundFrameCsv(root);
            if (tracked is null) return (null, true, null);
            await WaitForAutoStopAsync(root, tracked);
            if (clearTracking) ClearTrackedCsv(root);
            return (tracked, true, null);
        }
        catch (Exception ex)
        {
            // A missing/corrupt pointer without a recoverable frame attempt
            // may be retired once no writer exists. Do not mask a pending
            // dispatch, live observer or stop failure for a known attempt.
            try
            {
                if (tracked is null && NoPresentMonRunning() && RecoverBoundFrameCsv(root) is null)
                {
                    if (clearTracking) ClearTrackedCsv(root);
                    return (tracked, true, null);
                }
            }
            catch (Exception cleanupError)
            {
                return (tracked, false,
                    "PresentMon cleanup unavailable: " + cleanupError.Message);
            }
            return (tracked, false, "PresentMon stop pending: " + ex.Message);
        }
    }

    public static async Task RunAsync(string packageRoot, string csv, bool restart,
        string? captureSessionId = null, Func<Task>? authorizedRestart = null)
    {
        if (!restart)
            throw new InvalidOperationException(
                "PresentMon stop must use the previously authorized observer; no second elevation.");
        if (captureSessionId is null)
            throw new InvalidDataException("PresentMon capture identity missing.");
        ObserverEvent(captureSessionId);
        var safeCsv = PresentMonLifecyclePolicy.ValidateOutputCsv(packageRoot, csv);
        var folder = CollectedCaptureStore.SessionFolder(packageRoot, captureSessionId);
        if (!Path.GetFullPath(safeCsv).StartsWith(
                Path.GetFullPath(folder) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("PresentMon CSV does not belong to this capture identity.");
        if (restart) PresentMonLifecyclePolicy.RequireWritableCapturePath(safeCsv);
        var resultPath = Path.Combine(Path.GetDirectoryName(safeCsv)!, ResultName);
        if (File.Exists(resultPath)) File.Delete(resultPath);

        if (authorizedRestart is not null)
        {
            // MO2 already holds the VERIFY token. Stop the previous tracked
            // writer before binding this attempt. Persist its pointer before
            // dispatch so an ambiguous reply cannot orphan a frame writer.
            var prior = await StopTrackedAsync(packageRoot);
            if (!prior.Stopped)
                throw new InvalidOperationException(prior.Error);
            Directory.CreateDirectory(Path.Combine(packageRoot, "RESULTS"));
            File.WriteAllText(TrackingFile(packageRoot), safeCsv);
            await authorizedRestart();
        }
        else
        {
            // Use the native GUI launcher, which prepares the private .NET 10
            // runtime even after Windows switches to the elevated token.
            var host = Path.Combine(packageRoot, PortablePackagePaths.RootLauncherName);
            var psi = new ProcessStartInfo(host)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = packageRoot,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            psi.ArgumentList.Add(CliSwitch);
            psi.ArgumentList.Add(restart ? "restart" : "stop");
            psi.ArgumentList.Add(safeCsv);
            psi.ArgumentList.Add(captureSessionId);

            // Direct has the same durable dispatch boundary as MO2. Bind
            // the pointer before elevation so an interrupted startup cannot
            // become an untracked active writer.
            Directory.CreateDirectory(Path.GetDirectoryName(safeCsv)!);
            WriteAtomicResult(resultPath, JsonSerializer.Serialize(new
                { ok = false, pending = true, sessionId = captureSessionId }));
            File.WriteAllText(TrackingFile(packageRoot), safeCsv);
            Process spawnedController;
            try
            {
                spawnedController = Process.Start(psi)
                    ?? throw new InvalidOperationException("Windows could not start the elevated PresentMon controller.");
            }
            catch (Exception ex)
            {
                // No child was dispatched (including declined UAC).
                WriteAtomicResult(resultPath, JsonSerializer.Serialize(new
                    { ok = false, sessionId = captureSessionId, detail = ex.Message }));
                throw;
            }
            using var controller = spawnedController;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try
            {
                await controller.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException("PresentMon controller did not finish; no new game launch was authorized.");
            }
            // Exit 4 explicitly means the managed controller may still
            // be alive. Other launcher/child exits settle the dispatch.
            if (controller.ExitCode != 4 && File.Exists(resultPath))
            {
                using var result = JsonDocument.Parse(File.ReadAllText(resultPath));
                if (result.RootElement.TryGetProperty("pending", out var pending) &&
                    pending.ValueKind == JsonValueKind.True)
                    WriteAtomicResult(resultPath, JsonSerializer.Serialize(new
                        { ok = false, sessionId = captureSessionId, detail = "Controller exited without startup proof." }));
            }
            if (controller.ExitCode != 0)
                throw new InvalidOperationException(
                    "Elevated GCO launcher failed (exit " + controller.ExitCode + "). No new game was started.");
        }

        // The native launcher returns once the private-runtime GUI host starts.
        // Wait for the elevated CHILD's atomic result, not the launcher's exit.
        var deadline = Stopwatch.StartNew();
        while (!File.Exists(resultPath) && deadline.Elapsed < TimeSpan.FromSeconds(20))
            await Task.Delay(100);
        if (!File.Exists(resultPath))
            throw new TimeoutException(
                "No result from elevated PresentMon controller; refusing an unverified second instance.");
        using (var result = JsonDocument.Parse(File.ReadAllText(resultPath)))
        {
            var item = result.RootElement;
            var success = item.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
            if (!success)
            {
                var detail = item.TryGetProperty("detail", out var node)
                    ? node.GetString() : "Unknown elevated-controller failure.";
                throw new InvalidOperationException("PresentMon controller failed: " + detail);
            }
            if (!item.TryGetProperty("sessionId", out var sid) ||
                !string.Equals(sid.GetString(), captureSessionId, StringComparison.OrdinalIgnoreCase) ||
                !item.TryGetProperty("observerPid", out var observerPid) ||
                !observerPid.TryGetInt32(out var observerProcessId) || observerProcessId <= 0)
                throw new InvalidDataException("PresentMon observer startup proof is incomplete.");
        }
        // Check the control channel from the NON-elevated GUI token too.
        // A start is not accepted if GCO cannot later request ETW shutdown.
        if (!ObserverReady(captureSessionId))
            throw new InvalidDataException("PresentMon observer control is unavailable to GCO.");
        if (restart)
        {
            Directory.CreateDirectory(Path.Combine(packageRoot, "RESULTS"));
            File.WriteAllText(TrackingFile(packageRoot), safeCsv);
        }
    }

    // The native observer holds the initial elevation and owns the ETW stop.
    // WPF only signals its per-attempt event; neither Collect nor Restore
    // requests another UAC prompt. A stopped/missing writer is harmless.
    public static async Task WaitForAutoStopAsync(string root, string csv,
        CancellationToken token = default)
    {
        var ownedCsv = PresentMonLifecyclePolicy.ValidateOutputCsv(root, csv);
        var resultPath = Path.Combine(Path.GetDirectoryName(ownedCsv)!, ResultName);
        int? pid = null;
        string? observerSession = BoundObserverSession(root, ownedCsv);
        if (File.Exists(resultPath))
        {
            JsonDocument? proof = null;
            try { proof = JsonDocument.Parse(File.ReadAllText(resultPath)); }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                if (!NoPresentMonRunning()) throw;
            }
            using (proof)
            {
                if (proof is not null)
                {
                    var item = proof.RootElement;
                    if (item.TryGetProperty("pending", out var pending) && pending.ValueKind == JsonValueKind.True)
                        throw new InvalidOperationException("PresentMon controller dispatch is still pending.");
                    if (item.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True)
                    {
                        if (!item.TryGetProperty("action", out var action) || action.GetString() != "restart" ||
                            !item.TryGetProperty("pid", out var writer) || !writer.TryGetInt32(out var recordedPid) ||
                            recordedPid <= 0)
                            throw new InvalidDataException("PresentMon startup proof is incomplete.");
                        pid = recordedPid;
                        if (item.TryGetProperty("sessionId", out var session) &&
                            session.ValueKind == JsonValueKind.String)
                        {
                            var id = session.GetString()!;
                            ObserverEvent(id); // validate exact capability, not a process-name guess
                            if ((observerSession is not null && observerSession != id) ||
                                !ownedCsv.StartsWith(Path.GetFullPath(CollectedCaptureStore.SessionFolder(root, id)) +
                                    Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("PresentMon observer identity does not match the capture.");
                            observerSession = id;
                        }
                    }
                }
            }
        }
        if (pid is null && !NoPresentMonRunning() && observerSession is null)
            throw new InvalidDataException("PresentMon startup proof is missing; stop remains unverified.");

        // Even after the writer exits, a native observer can still be in the
        // named-ETW shutdown path. Its stop event must close before a fresh
        // START can reuse the GCO ETW session name. Never kill a process.
        if (observerSession is not null && ObserverReady(observerSession))
        {
            try { RequestObserverStop(observerSession); }
            catch (WaitHandleCannotBeOpenedException) { /* observer exited */ }
        }
        for (var attempt = 0; attempt < 80; attempt++)
        {
            token.ThrowIfCancellationRequested();
            bool writerGone = pid is int writerPid ? !WriterPidRunning(writerPid) : NoPresentMonRunning();
            bool observerGone = observerSession is null || !ObserverReady(observerSession);
            if (writerGone && observerGone) return;
            await Task.Delay(250, token);
        }
        throw new TimeoutException("PresentMon writer or observer is still active. Close Cyberpunk and retry.");
    }

    // Share process ownership classification with the elevated start
    // controller. A foreign PresentMon must not block a native-only capture
    // when GCO has no tracked or running collector of its own.
    private static bool IsOwnedExecutable(string root, string livePath, string officialHash)
    {
        if (PresentMonLifecyclePolicy.IsOwnedProcess(root, livePath)) return true;
        var suffix = Path.Combine("components", "presentmon", "PresentMon.exe");
        return livePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(livePath) &&
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(livePath)))
                .Equals(officialHash, StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasOwnedRunning(string root)
    {
        var exe = PresentMonLifecyclePolicy.Executable(root);
        if (!File.Exists(exe)) return false;
        var officialHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)));
        foreach (var process in Process.GetProcessesByName("PresentMon"))
        {
            using (process)
            {
                if (process.HasExited) continue;
                var livePath = process.MainModule?.FileName ??
                    throw new InvalidOperationException("Cannot verify active PresentMon ownership.");
                if (IsOwnedExecutable(root, livePath, officialHash)) return true;
            }
        }
        return false;
    }

    public static int ExecuteElevated(string action, string outputCsv,
        string captureSessionId)
    {
        string? resultPath = null;
        try
        {
            var root = PortablePackagePaths.CurrentPackageRoot();
            var csv = PresentMonLifecyclePolicy.ValidateOutputCsv(root, outputCsv);
            ObserverEvent(captureSessionId);
            var expectedFolder = CollectedCaptureStore.SessionFolder(root, captureSessionId);
            if (!csv.StartsWith(Path.GetFullPath(expectedFolder) +
                    Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("PresentMon session identity does not match CSV.");
            resultPath = Path.Combine(Path.GetDirectoryName(csv)!, ResultName);
            Directory.CreateDirectory(Path.GetDirectoryName(csv)!);
            if (action is not ("restart" or "stop"))
                throw new ArgumentException("Unrecognized PresentMon operation.");
            if (action == "restart") PresentMonLifecyclePolicy.RequireWritableCapturePath(csv);
            var bundle = ComponentBundleVerifier.Inspect(root);
            if (!bundle.Ready)
                throw new InvalidDataException("GCO component identity verification failed: " + bundle.Detail);

            var presentMon = PresentMonLifecyclePolicy.Executable(root);
            var officialHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(presentMon)));

            // Serialize all GCO windows (including after app restarts). Without
            // this gate two elevated helpers could both observe no PresentMon
            // and create two capture processes simultaneously.
            using var gate = new Mutex(false, @"Local\GCO_PresentMon_Single_Instance");
            bool gateHeld;
            try { gateHeld = gate.WaitOne(TimeSpan.FromSeconds(15)); }
            catch (AbandonedMutexException) { gateHeld = true; }
            if (!gateHeld)
                throw new TimeoutException("Another GCO PresentMon restart is still running.");
            try
            {
            var ownedPids = new List<int>();
            foreach (var process in Process.GetProcessesByName("PresentMon"))
            {
                using (process)
                {
                    if (process.HasExited) continue;
                    string livePath;
                    try
                    {
                        livePath = process.MainModule?.FileName ??
                            throw new InvalidOperationException("Could not identify running PresentMon executable.");
                    }
                    catch (Win32Exception ex)
                    {
                        throw new InvalidOperationException(
                            "Cannot inspect PresentMon PID " + process.Id +
                            "; refusing to manipulate an unverified process.", ex);
                    }
                    if (!IsOwnedExecutable(root, livePath, officialHash))
                        throw new InvalidOperationException(
                            "Non-GCO PresentMon PID " + process.Id +
                            " is running. Close it manually before GCO capture.");
                    ownedPids.Add(process.Id);
                }
            }

            // PresentMon 2.6.0 supports a graceful, source-owned session stop.
            // Never Process.Kill() the CSV writer before it has flushed.
            if (ownedPids.Count > 0 || action == "stop")
            {
                var stop = new ProcessStartInfo(presentMon)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(presentMon)!
                };
                foreach (var arg in PresentMonLifecyclePolicy.StopArguments())
                    stop.ArgumentList.Add(arg);
                using var stopping = Process.Start(stop) ??
                    throw new InvalidOperationException("PresentMon session terminator did not start.");
                if (!stopping.WaitForExit(15000))
                    throw new TimeoutException("PresentMon session termination did not complete.");
                if (!PresentMonLifecyclePolicy.StopExitAccepted(stopping.ExitCode, ownedPids.Count))
                    throw new InvalidOperationException(
                        "PresentMon session terminator exited " + stopping.ExitCode + ".");
                foreach (var ownedPid in ownedPids)
                {
                    try
                    {
                        using var previous = Process.GetProcessById(ownedPid);
                        if (!previous.WaitForExit(15000))
                            throw new TimeoutException(
                                "Previous PresentMon PID " + ownedPid + " did not flush and exit.");
                    }
                    catch (ArgumentException) { /* PID has exited */ }
                }
            }

            int? pid = null;
            int? observerPid = null;
            if (action == "restart")
            {
                var launch = new ProcessStartInfo(presentMon)
                {
                    UseShellExecute = false,
                    CreateNoWindow = !ShowPresentMonDiagnosticConsole,
                    WorkingDirectory = Path.GetDirectoryName(presentMon)!
                };
                foreach (var argument in PresentMonLifecyclePolicy.StartArguments(
                    csv, showConsoleStats: ShowPresentMonDiagnosticConsole))
                    launch.ArgumentList.Add(argument);
                // This controller already runs elevated. Do NOT also pass
                // --restart_as_admin or request a second UAC transition.
                using var spawned = Process.Start(launch)
                    ?? throw new InvalidOperationException("PresentMon did not launch.");
                if (spawned.WaitForExit(800))
                    throw new InvalidOperationException(
                        "PresentMon exited immediately (code " + spawned.ExitCode + ").");
                pid = spawned.Id;
                // Spawn the tiny native observer from THIS elevated token.
                // It has the privilege to gracefully stop the same named ETW
                // session later, without another UAC or a resident managed UI.
                try
                {
                    var native = Path.Combine(root, PortablePackagePaths.RootLauncherName);
                    var monitorStart = new ProcessStartInfo(native)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = root
                    };
                    monitorStart.ArgumentList.Add("--presentmon-observe");
                    monitorStart.ArgumentList.Add(spawned.Id.ToString(
                        System.Globalization.CultureInfo.InvariantCulture));
                    monitorStart.ArgumentList.Add(captureSessionId);
                    using var monitor = Process.Start(monitorStart) ??
                        throw new InvalidOperationException("Native PresentMon observer failed to launch.");
                    var ready = false;
                    for (var i = 0; i < 100; i++)
                    {
                        if (monitor.HasExited)
                            throw new InvalidOperationException(
                                "Native PresentMon observer exited " + monitor.ExitCode + ".");
                        if (ObserverReady(captureSessionId))
                        {
                            ready = true;
                            break;
                        }
                        Thread.Sleep(50);
                    }
                    if (!ready)
                        throw new TimeoutException("Native PresentMon observer did not initialize.");
                    observerPid = monitor.Id;
                }
                catch
                {
                    // Startup is not admitted if no authorized stop path was
                    // established. Gracefully end this writer before failure.
                    try
                    {
                        var stop = new ProcessStartInfo(presentMon)
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            WorkingDirectory = Path.GetDirectoryName(presentMon)!
                        };
                        foreach (var arg in PresentMonLifecyclePolicy.StopArguments())
                            stop.ArgumentList.Add(arg);
                        using var ending = Process.Start(stop);
                        if (ending is not null && ending.WaitForExit(15000))
                            spawned.WaitForExit(15000);
                    }
                    catch (Exception cleanup)
                    {
                        Trace.TraceWarning("PresentMon startup rollback: " + cleanup);
                    }
                    throw;
                }
            }

            WriteAtomicResult(resultPath, JsonSerializer.Serialize(new
            {
                ok = true,
                action,
                pid,
                observerPid,
                sessionId = captureSessionId,
                detail = action == "restart"
                    ? "GCO PresentMon recording and authorized native observer started."
                    : "GCO PresentMon ETW session ended gracefully; CSV writer exited."
            }));
            return 0;
            }
            finally { gate.ReleaseMutex(); }
        }
        catch (Exception ex)
        {
            try
            {
                if (resultPath is not null)
                    WriteAtomicResult(resultPath,
                        JsonSerializer.Serialize(new { ok = false, sessionId = captureSessionId, detail = ex.Message }));
            }
            catch { /* real failure is still the nonzero exit code */ }
            return 2;
        }
    }

    private static void WriteAtomicResult(string resultPath, string content)
    {
        var temp = resultPath + ".tmp";
        File.WriteAllText(temp, content);
        File.Move(temp, resultPath, overwrite: true);
    }
}
