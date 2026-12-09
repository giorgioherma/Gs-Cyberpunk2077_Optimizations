using System.Diagnostics;
using System.Text.Json;

namespace GTotalOptimizer.Core;

// The unified application coordinates the owners' existing transactions;
// it does not implement a second native profiler installer.
public sealed record LiveProfilerState(
    string Cet, bool CetManaged, bool CetCaptureReady,
    string Grsp, bool GrspManaged, bool GrspCaptureReady)
{
    public bool BothInstalled => Cet == "PROFILER_ACTIVE" && CetManaged &&
                                 Grsp == "INSTALLED_CURRENT" && GrspManaged;
    public bool CleanForInstall => Cet == "OFFICIAL" && !CetManaged &&
                                   Grsp == "NOT_INSTALLED" && !GrspManaged;
    public bool BothCaptured => BothInstalled && CetCaptureReady && GrspCaptureReady;

    // The two source owners decide capture completion. A journal alone means
    // only that profiler files were installed; it never unlocks collection.
    public bool CanCollect(bool hasCurrentSession, bool gameRunning) =>
        hasCurrentSession && !gameRunning && BothCaptured;
    public bool CanLaunch(bool hasCurrentSession, bool gameRunning) =>
        hasCurrentSession && !gameRunning && BothInstalled && !BothCaptured;
}

public sealed record ProfilerWorkflowResult(
    bool Ok, string Detail, string? CetArchive = null, string? GrspArchive = null,
    bool CaptureVerified = false, bool RestoreVerified = false);

public static class LiveProfilerStateParser
{
    public static LiveProfilerState Parse(string cetJson, string grspJson)
    {
        using var cetDoc = JsonDocument.Parse(cetJson);
        using var grspDoc = JsonDocument.Parse(grspJson);
        var c = cetDoc.RootElement;
        var r = grspDoc.RootElement;
        if (!c.TryGetProperty("ok", out var cok) || cok.ValueKind != JsonValueKind.True ||
            !c.TryGetProperty("cet", out var state) || state.ValueKind != JsonValueKind.String ||
            !c.TryGetProperty("managed", out var managed) ||
            !c.TryGetProperty("captureReadyForCollection", out var ready) ||
            !r.TryGetProperty("ok", out var rok) || rok.ValueKind != JsonValueKind.True ||
            !r.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("State", out var grState) || grState.ValueKind != JsonValueKind.String ||
            !result.TryGetProperty("ManagedStatePresent", out var grManaged) ||
            !result.TryGetProperty("CompletedCaptureCount", out var grCount) ||
            !result.TryGetProperty("LegacyDllPresent", out var legacy))
            throw new InvalidDataException("Profiler owner status schema changed; do not install or restore.");
        if (managed.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            ready.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            grManaged.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            grCount.ValueKind != JsonValueKind.Number ||
            legacy.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("Profiler owner status types are not recognized.");

        // A legacy REDscript profiler prevents a clean new installation.
        var gr = legacy.GetBoolean() ? "LEGACY_GRSP_PRESENT" : grState.GetString()!;
        return new LiveProfilerState(state.GetString()!, managed.GetBoolean(), ready.GetBoolean(),
            gr, grManaged.GetBoolean(), grCount.GetInt32() > 0);
    }
}

public sealed record Mo2CaptureIdentity(string SessionId, string GameRoot,
    string InstanceDirectory, string Profile, string? ApplicationDirectory)
{
    public bool Matches(Mo2ProfileSelection selection) =>
        selection.Recognized &&
        string.Equals(GameRoot, Path.GetFullPath(selection.GameDirectory).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase) &&
        string.Equals(InstanceDirectory, Path.GetFullPath(selection.InstanceDirectory).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Profile, selection.Profile, StringComparison.OrdinalIgnoreCase) &&
        (ApplicationDirectory is null ||
            string.Equals(ApplicationDirectory,
                Path.GetFullPath(selection.ApplicationDirectory).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase));
}

public sealed class UnifiedProfilerWorkflow
{
    private readonly string packageRoot;
    private readonly string? mo2LocalAppData;
    private readonly ComponentCommandRunner owner = new();
    private string Journal => Path.Combine(packageRoot, "RESULTS", "GCO-active-profile-session.json");

    public UnifiedProfilerWorkflow(string packageRoot) : this(packageRoot, null) { }

    // Explicit isolated test root; the shipped application uses LocalAppData.
    internal UnifiedProfilerWorkflow(string packageRoot, string? mo2LocalAppData)
    {
        this.packageRoot = Path.GetFullPath(packageRoot);
        this.mo2LocalAppData = mo2LocalAppData;
    }
    public bool HasRecoveryJournal => File.Exists(Journal);

    public FrameworkPreflightResult InspectFrameworks(string game)
    {
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        return !bundle.Ready ? new FrameworkPreflightResult(new[] { bundle.Detail }) :
            FrameworkPreflight.Inspect(game, bundle.Target);
    }

    public FrameworkPreflightResult InspectInstalledFrameworks(string game, LiveProfilerState state)
    {
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        if (!bundle.Ready) return new(new[] { bundle.Detail });
        if (bundle.Target == FrameworkTarget.Cyberpunk231)
            return HasInstalledFrameworkBaseline(game, state)
                ? FrameworkPreflightResult.FromVerifiedInstalledBaseline()
                : FrameworkPreflight.Inspect(game, bundle.Target);
        if (!state.BothInstalled || !SessionTargetMatches(game, bundle, verifyGame: false) || !InstalledStage())
            return new(new[] { "CP2.5 session or owner identity changed; restore is required." }) { Target = bundle.Target };
        string original = Path.Combine(game, "bin", "x64", "plugins", ".cet_runtime_profiler",
            "cyber_engine_tweaks.ORIGINAL.asi");
        return FrameworkPreflight.Inspect(game, bundle.Target, original);
    }

    private bool InstalledStage()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
            var root = doc.RootElement;
            return root.TryGetProperty("stage", out var stage) &&
                stage.ValueKind == JsonValueKind.String &&
                stage.GetString() is ("both-installed" or "capture-attempt") &&
                root.TryGetProperty("sessionId", out var id) && id.ValueKind == JsonValueKind.String &&
                id.GetString() is { Length: 32 } session && session.All(Uri.IsHexDigit);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { return false; }
    }

    // Legacy journals stay recoverable. A new CP2.5 session must retain its
    // exact package-manifest identity. This is an admission check, not a
    // prerequisite for the independent source-owner restore operation.
    private bool SessionTargetMatches(string game, VerifiedBundle? bundle = null, bool verifyGame = true)
    {
        try
        {
            if (!HasSessionForGame(game)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
            var root = doc.RootElement;
            bundle ??= ComponentBundleVerifier.Inspect(packageRoot);
            if (!root.TryGetProperty("targetGame", out var target))
                return bundle.Target == FrameworkTarget.Cyberpunk231 &&
                    (!File.Exists(Path.Combine(packageRoot, "components", "manifest.json")) || bundle.Ready);
            return bundle.Ready && bundle.Target == FrameworkTarget.Cyberpunk25 &&
                target.GetString() == "2.5" &&
                root.TryGetProperty("packageManifestSha256", out var digest) &&
                string.Equals(digest.GetString(), bundle.ManifestSha256, StringComparison.OrdinalIgnoreCase) &&
                (!verifyGame || FrameworkPreflight.HasCp25ExecutableIdentity(game));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private void BindTarget(System.Text.Json.Nodes.JsonObject journal, bool preserveExisting,
        VerifiedBundle? expectedBundle = null)
    {
        if (preserveExisting && File.Exists(Journal))
        {
            var previous = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Journal))!.AsObject();
            if (previous.ContainsKey("targetGame"))
            {
                journal["targetGame"] = previous["targetGame"]?.DeepClone();
                journal["packageManifestSha256"] = previous["packageManifestSha256"]?.DeepClone();
            }
            return;
        }
        // Only a freshly verified CP2.5 package writes the new identity.
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        if (!bundle.Ready && (expectedBundle is not null || File.Exists(Path.Combine(packageRoot, "components", "manifest.json"))))
            throw new InvalidDataException("Package verification failed before session binding: " + bundle.Detail);
        if (expectedBundle is not null && (bundle.Target != expectedBundle.Target ||
            bundle.ManifestSha256 != expectedBundle.ManifestSha256))
            throw new InvalidDataException("Package changed after admission; no new install is authorized.");
        if (bundle.Ready && bundle.Target == FrameworkTarget.Cyberpunk25)
        {
            journal["targetGame"] = "2.5";
            journal["packageManifestSha256"] = bundle.ManifestSha256;
        }
    }

    // Profiler-owned game-side transaction markers identify whether RESTORE
    // should be offered when GCO's session journal is absent or unreadable.
    // Only the source-owner managers may interpret/mutate these installations.
    public bool HasOwnerRestoreState(string? game)
    {
        if (string.IsNullOrWhiteSpace(game)) return false;
        try
        {
            var root = Normalize(game);
            return Directory.Exists(Path.Combine(root, "bin", "x64", "plugins",
                       ".cet_runtime_profiler")) ||
                   File.Exists(Path.Combine(root, "red4ext", "plugins",
                       "G-REDscript-Profiler", ".manager_state.json"));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException
            or PathTooLongException)
        {
            return false;
        }
    }

    public bool RestoreActionAvailable(string? game) =>
        HasRecoveryJournal || HasOwnerRestoreState(game);

    // Recover the original target from the durable session, not mutable UI
    // settings. This works even if the game exe / preflight is now unavailable.
    // Never infer a path from partial or corrupt journal data.
    public string? ReadRecoveryGameRoot()
    {
        if (!HasRecoveryJournal) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
            if (!doc.RootElement.TryGetProperty("gameRoot", out var root) ||
                root.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(root.GetString()) ||
                !Path.IsPathFullyQualified(root.GetString()!))
                return null;
            return Normalize(root.GetString()!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            return null;
        }
    }

    // This ID is used only for stopping GCO-owned PresentMon on recovery.
    // Restoring the original native files must not require a completed capture.
    public string? ReadRecoverySessionId(string game)
    {
        if (!HasSessionForGame(game)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
            if (!doc.RootElement.TryGetProperty("sessionId", out var id) ||
                id.ValueKind != JsonValueKind.String) return null;
            var value = id.GetString();
            return value is { Length: 32 } &&
                   value.All(Uri.IsHexDigit) ? value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // The recovery journal is package-wide, but its owner is one game root.
    // A different selected installation must not acquire the old session's
    // RESTORE button, nor start a new install while recovery is outstanding.
    // After the owners verify restoration, RestoreOwnedAsync removes Journal
    // and the normal INSTALL state returns without a separate UI flag.
    public bool HasSessionForGame(string game)
    {
        if (string.IsNullOrWhiteSpace(game) || !HasRecoveryJournal) return false;
        try
        {
            var saved = ReadRecoveryGameRoot();
            return saved is not null &&
                   string.Equals(saved, Normalize(game),
                       StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool GameRunning() => Process.GetProcessesByName("Cyberpunk2077").Length != 0;
    private static string Normalize(string game) => Path.GetFullPath(game).TrimEnd(Path.DirectorySeparatorChar);
    private string Exe(BackendKind kind) => BackendLocator.Executable(packageRoot, kind);

    private string OwnerStaging(string id, BackendKind kind) =>
        Path.Combine(packageRoot, "RESULTS", ".staging", id,
            kind == BackendKind.Cet ? "CET" : "REDscript");

    // Only the one owner archive in the current session's GCO-private stage
    // can be recovered after an interrupted Collect. Never scan older sessions.
    private string? StagedArchive(string id, BackendKind kind)
    {
        var root = OwnerStaging(id, kind);
        if (!Directory.Exists(root)) return null;
        if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
            Directory.EnumerateFiles(root).Any())
            throw new InvalidDataException("GCO owner staging root changed; refusing to reuse it.");
        var candidates = Directory.EnumerateDirectories(root).ToArray();
        if (candidates.Length == 0) return null;
        if (candidates.Length != 1 ||
            (File.GetAttributes(candidates[0]) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Ambiguous or linked owner staging output; refusing collection.");
        var expected = kind == BackendKind.Cet ? "CET_Summary.json" : "GRSP_Summary.json";
        return File.Exists(Path.Combine(candidates[0], expected)) ? candidates[0] : null;
    }

    // Distinct per-owner staging evidence can survive interrupted collection.
    public (bool Cet, bool Redscript) PendingStagedNativeCaptures(string game)
    {
        if (!HasCaptureAttempt(game)) return (false, false);
        try
        {
            var id = SessionId();
            return (StagedArchive(id, BackendKind.Cet) is not null,
                StagedArchive(id, BackendKind.Grsp) is not null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException
            or UnauthorizedAccessException)
        {
            return (false, false);
        }
    }

    public bool HasPendingStagedNativeArchive(string game)
    {
        var staged = PendingStagedNativeCaptures(game);
        return staged.Cet || staged.Redscript;
    }

    // Called only after a deliberate Capture Again, never on GUI unload.
    // Stage ID is the verified journal identity; fail closed on unknown files.
    private void DiscardPendingStaging(string id)
    {
        var root = Path.Combine(packageRoot, "RESULTS", ".staging", id);
        if (!Directory.Exists(root)) return;
        void Check(string folder, bool directChild = false)
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked GCO staging directory cannot be discarded.");
            foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
            {
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked GCO staging entry cannot be discarded.");
                if (directChild &&
                    (!Directory.Exists(entry) ||
                     Path.GetFileName(entry) is not ("CET" or "REDscript")))
                    throw new InvalidDataException("Unexpected file in GCO staging root; preserving.");
                if (Directory.Exists(entry)) Check(entry);
            }
        }
        var parent = Path.GetDirectoryName(root)!;
        if (!Directory.Exists(parent) ||
            (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Linked owner staging parent refused.");
        Check(root, directChild: true);
        Directory.Delete(root, recursive: true);
        if (!Directory.EnumerateFileSystemEntries(parent).Any())
            Directory.Delete(parent);
    }

    private async Task<ComponentCommandResult> Run(BackendKind kind, string command,
        string game, CancellationToken token) =>
        await owner.RunAsync(kind, Exe(kind), command, game, token,
            resultsRoot: command == "collect" ? OwnerStaging(SessionId(), kind) : null);

    // Only a verified owner-produced staging archive can be deleted after GCO
    // has copied and hashed its complete payload into the collected session.
    private void RetireStagedArchive(string id, BackendKind kind, string? archive)
    {
        if (string.IsNullOrWhiteSpace(archive))
            throw new InvalidDataException("No owner collection archive to retire.");
        var root = Path.GetFullPath(OwnerStaging(id, kind))
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(archive);
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Directory.Exists(target))
            throw new InvalidDataException("Owner archive is outside the GCO staging root.");
        // String containment alone is insufficient if any staging ancestor
        // is a junction. Never delete through an unverified parent.
        var ancestor = Path.GetDirectoryName(target);
        var package = Path.GetFullPath(packageRoot).TrimEnd(Path.DirectorySeparatorChar);
        while (ancestor is not null &&
            ancestor.Length >= package.Length &&
            ancestor.StartsWith(package, StringComparison.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(ancestor) ||
                (File.GetAttributes(ancestor) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked or missing GCO staging ancestor refused.");
            if (string.Equals(ancestor, package, StringComparison.OrdinalIgnoreCase))
                break;
            ancestor = Path.GetDirectoryName(ancestor);
        }
        if (ancestor is null || !string.Equals(ancestor, package, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Staging archive parent is outside package root.");
        void Check(string dir)
        {
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked owner staging directory refused.");
            foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
            {
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked owner staging entry refused.");
                if (Directory.Exists(entry)) Check(entry);
            }
        }
        Check(target);
        Directory.Delete(target, recursive: true);
        // A successful Collect must not leave empty .staging/session folders
        // mixed into the user's permanent RESULTS archive listing.
        var stopAt = Path.Combine(packageRoot, "RESULTS");
        var parent = Path.GetDirectoryName(target);
        while (parent is not null &&
            !string.Equals(parent, stopAt, StringComparison.OrdinalIgnoreCase) &&
            Directory.Exists(parent) &&
            !Directory.EnumerateFileSystemEntries(parent).Any())
        {
            Directory.Delete(parent);
            parent = Path.GetDirectoryName(parent);
        }
    }

    private static ComponentCommandResult Require(ComponentCommandResult result)
    {
        if (!result.Ok || string.IsNullOrWhiteSpace(result.RawJson))
            throw new InvalidOperationException(result.Kind + " " + result.Command + ": " + result.Detail);
        return result;
    }

    public async Task<LiveProfilerState> InspectAsync(string game, CancellationToken token = default)
    {
        var c = Require(await Run(BackendKind.Cet, "status", game, token));
        var g = Require(await Run(BackendKind.Grsp, "status", game, token));
        return LiveProfilerStateParser.Parse(c.RawJson!, g.RawJson!);
    }

    // The strict framework preflight ran before this session installed its
    // temporary profiler binaries. Only a matching journal and verified owner
    // state may retain that approval while CET's native file is replaced.
    public bool HasInstalledFrameworkBaseline(string game, LiveProfilerState state)
    {
        if (!state.BothInstalled || !HasRecoveryJournal) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
            var data = doc.RootElement;
            if (!data.TryGetProperty("gameRoot", out var gamePath) ||
                gamePath.ValueKind != JsonValueKind.String ||
                !string.Equals(gamePath.GetString(), Normalize(game),
                    StringComparison.OrdinalIgnoreCase) ||
                !data.TryGetProperty("sessionId", out var id) ||
                id.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(id.GetString()) ||
                !data.TryGetProperty("stage", out var stage) ||
                stage.ValueKind != JsonValueKind.String)
                return false;
            // v1.2.1 sessions used these same two durable stages after
            // preflight and owner installations; both remain compatible.
            if (stage.GetString() is not ("both-installed" or "capture-attempt") ||
                !SessionTargetMatches(game, verifyGame: false)) return false;
            var bundle = ComponentBundleVerifier.Inspect(packageRoot);
            return bundle.Target != FrameworkTarget.Cyberpunk25 ||
                InspectInstalledFrameworks(game, state).Ready;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException)
        {
            return false;
        }
    }

    private string? JournalSessionId()
    {
        if (!File.Exists(Journal)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
        return doc.RootElement.TryGetProperty("sessionId", out var id) &&
               id.ValueKind == JsonValueKind.String ? id.GetString() : null;
    }

    public CollectedCaptureIndex? ReadCollected(string game, bool verifyHashes = false)
    {
        if (!OwnsSession(game) || !SessionTargetMatches(game, verifyGame: false)) return null;
        var id = JournalSessionId();
        if (id is null) return null;
        var saved = CollectedCaptureStore.Read(packageRoot, game, id, verifyHashes);
        // Before the first capture the install journal legitimately has no index.
        if (File.Exists(Path.Combine(CollectedCaptureStore.SessionFolder(packageRoot, id), "collection.json")))
            CollectedCaptureStore.RequirePackageIdentity(packageRoot, saved, verifyGame: false);
        return saved;
    }

    private string SessionId() => JournalSessionId() ??
        throw new InvalidDataException("Profiler journal lacks a capture session identity. Use owner recovery.");

    private string? JournalGame()
    {
        if (!File.Exists(Journal)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
        if (!doc.RootElement.TryGetProperty("gameRoot", out var game) ||
            game.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("Stored profiler session is invalid. Owner recovery required.");
        return game.GetString();
    }

    private void WriteJournal(string game, string stage, string? newSessionId = null,
        VerifiedBundle? expectedBundle = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
        var temp = Journal + ".tmp";
        var id = newSessionId ?? JournalSessionId() ?? Guid.NewGuid().ToString("N");
        var data = JsonSerializer.SerializeToNode(new
        {
            gameRoot = Normalize(game), stage, sessionId = id,
            updatedUtc = DateTimeOffset.UtcNow
        })!.AsObject();
        BindTarget(data, preserveExisting: stage != "install-started", expectedBundle: expectedBundle);
        File.WriteAllText(temp, data.ToJsonString());
        File.Move(temp, Journal, overwrite: true);
    }

    // MO2 uses the same package-level attempt journal and capture store.
    // Its separate deployment journal proves the virtual layer, NOT a
    // physical owner install. Do not admit it through Direct owner gates.
    public bool HasMo2CaptureAttempt
    {
        get
        {
            if (!HasRecoveryJournal) return false;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
                return doc.RootElement.TryGetProperty("stage", out var stage) &&
                    stage.ValueKind == JsonValueKind.String &&
                    stage.GetString() == "mo2-capture-attempt";
            }
            catch (IOException) { return false; }
            catch (JsonException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    public Mo2CaptureIdentity? ReadMo2CaptureIdentity()
    {
        if (!HasMo2CaptureAttempt) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
        var root = doc.RootElement;
        string ReadPath(string key)
        {
            var value = root.GetProperty(key).GetString();
            if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
                throw new InvalidDataException("MO2 capture source path is invalid: " + key);
            return Normalize(value);
        }
        var game = ReadPath("gameRoot");
        var id = ReadRecoverySessionId(game) ??
            throw new InvalidDataException("MO2 capture identity is invalid.");
        var profile = root.GetProperty("mo2Profile").GetString();
        if (string.IsNullOrWhiteSpace(profile))
            throw new InvalidDataException("MO2 capture profile is missing.");
        // Earlier GCO development journals did not store the application
        // path. They still bind the instance, profile and game; current
        // companion discovery must authenticate the saved application.
        var app = root.TryGetProperty("mo2Application", out _) ? ReadPath("mo2Application") : null;
        return new(id, game, ReadPath("mo2Instance"), profile, app);
    }

    public Mo2OverlayPreparation? ResumeMo2CaptureAttempt(Mo2ProfileSelection selection,
        string? localAppData = null) =>
        ResumeMo2Attempt(selection, localAppData, allowReset: false);

    // Prepared/retired journals may be resumed for cleanup only, never for
    // collection or a second dispatch of the same mapper.
    public Mo2OverlayPreparation? ResumeMo2CaptureForReset(Mo2ProfileSelection selection) =>
        ResumeMo2Attempt(selection, mo2LocalAppData, allowReset: true);

    private Mo2OverlayPreparation? ResumeMo2Attempt(Mo2ProfileSelection selection,
        string? localAppData, bool allowReset)
    {
        var identity = ReadMo2CaptureIdentity() ??
            throw new InvalidOperationException("No matching MO2 capture attempt.");
        if (!identity.Matches(selection) || selection.CandidateSource is null)
            throw new InvalidDataException("Selected MO2 profile does not match the capture.");
        // Require the existing package's durable index. A deployment
        // journal alone is not evidence of a GCO capture.
        var saved = ReadCollected(identity.GameRoot, verifyHashes: true);
        if (saved is null || saved.Restored)
            throw new InvalidDataException("MO2 capture index is unavailable or already restored.");
        return Mo2ProfilerOverlayBuilder.ReadLaunchedPreparation(identity,
            selection.CandidateSource, localAppData ?? mo2LocalAppData,
            allowRetiredCollected: CaptureAdmissionPolicy.CanContinue(saved, presentMonStopped: true),
            allowReset: allowReset);
    }

    // Direct mode retains its verified framework baseline during a native
    // profiler install. For MO2, substitute only CET's verified original
    // binary, leaving every other selected-profile framework check live.
    public FrameworkPreflightResult InspectMo2Frameworks(Mo2ProfileSelection selection)
    {
        var stack = selection.CandidateSource ??
            throw new InvalidDataException("Selected MO2 framework inventory is unavailable.");
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        if (!bundle.Ready) return new(new[] { bundle.Detail });
        return FrameworkPreflight.InspectMo2(selection.GameDirectory, stack,
            VerifiedMo2FrameworkCet(selection), bundle.Target);
    }

    internal string? VerifiedMo2FrameworkCet(Mo2ProfileSelection selection)
    {
        var identity = ReadMo2CaptureIdentity();
        if (identity is null || !identity.Matches(selection) || selection.CandidateSource is null)
            return null;
        var prepared = ResumeMo2CaptureAttempt(selection, mo2LocalAppData);
        return prepared is null ? null :
            Mo2ProfilerOverlayBuilder.VerifiedOriginalCetForFrameworkCheck(
                prepared, identity, selection.CandidateSource);
    }

    // The only MO2-specific collection boundary is the owner-installed
    // disposable fixture. Use the same owner status, collect and reset
    // operations as Direct, but never pass the live game to them.
    private (string Fixture, System.Text.Json.Nodes.JsonObject Journal) Mo2CaptureFixture(
        string game, Mo2ProfileSelection selection, bool project)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Cyberpunk before collecting.");
        var identity = ReadMo2CaptureIdentity() ??
            throw new InvalidOperationException("No matching MO2 capture attempt.");
        if (!identity.Matches(selection) || !OwnsSession(game) || !SessionTargetMatches(game, verifyGame: false))
            throw new InvalidDataException("Selected MO2 capture or package identity changed.");
        // Resolve again at the actual owner operation, not only at UI refresh.
        // A changed output root or newly enabled result-bearing mod refuses.
        var fresh = Mo2SourceInspector.Resolve(identity.GameRoot,
            Mo2SourceInspector.Discover(identity.InstanceDirectory), identity.Profile);
        selection = selection with { CandidateSource = fresh };
        var prepared = ResumeMo2CaptureAttempt(selection, mo2LocalAppData) ??
            throw new InvalidOperationException("MO2 launch is not acknowledged.");
        if (!Mo2ProfilerOverlayBuilder.CanRestartCompletedTest(prepared))
            throw new InvalidOperationException("Wait for Cyberpunk to close.");
        var journal = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(prepared.JournalFile))!.AsObject();
        var fixture = journal["fixtureRoot"]!.GetValue<string>();
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        if (!bundle.Ready || bundle.CetExecutable is null ||
            (bundle.Target == FrameworkTarget.Cyberpunk25 &&
             journal["packageManifestSha256"]?.GetValue<string>() != bundle.ManifestSha256))
            throw new InvalidDataException("Bundled profiler or prepared overlay provenance changed.");
        var patterns = journal["cetResultPatterns"]?.Deserialize<string[]>() ??
            throw new InvalidDataException("CET owner result policy is missing.");
        if (!patterns.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(
                Mo2NativeOutputReset.ReadCetPatterns(bundle.CetExecutable)))
            throw new InvalidDataException("CET owner result policy changed.");
        if (selection.CandidateSource!.EffectiveFiles.Any(pair =>
            Mo2NativeOutputReset.IsNativeResult(pair.Key, patterns) &&
            pair.Value.FromMo2 && pair.Value.Owner != "(MO2 Overwrite)"))
            throw new InvalidDataException("Profiler results inside an enabled MO2 mod cannot be collected safely.");
        if (project) Mo2NativeOutputReset.ProjectForCollection(journal, fixture);
        return (fixture, journal);
    }

    public async Task<LiveProfilerState> InspectMo2CaptureAsync(string game,
        Mo2ProfileSelection selection, CancellationToken token = default)
    {
        var source = Mo2CaptureFixture(game, selection, project: true);
        return await InspectAsync(source.Fixture, token);
    }

    public void BeginMo2CaptureAttempt(Mo2ProfileSelection selection,
        Mo2OverlayPreparation prepared)
    {
        if (GameRunning()) throw new InvalidOperationException("Cyberpunk is running.");
        if (!selection.Recognized || selection.CandidateSource is null ||
            !Path.IsPathFullyQualified(selection.InstanceDirectory) ||
            !Path.IsPathFullyQualified(selection.ApplicationDirectory) ||
            !Path.IsPathFullyQualified(selection.GameDirectory) ||
            !string.Equals(selection.Profile, prepared.Profile, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("MO2 capture source identity is unverified.");
        if (HasRecoveryJournal)
            throw new InvalidOperationException("A previous GCO capture requires recovery.");
        Mo2ProfilerOverlayBuilder.VerifyPrepared(prepared, selection.CandidateSource);
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        using (var deployment = JsonDocument.Parse(File.ReadAllText(prepared.JournalFile)))
        {
            if (!string.Equals(Normalize(deployment.RootElement.GetProperty("gameRoot").GetString()!),
                    Normalize(selection.GameDirectory), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("MO2 deployment belongs to a different game.");
            var bound = deployment.RootElement.TryGetProperty("packageManifestSha256", out var digest) &&
                        digest.ValueKind == JsonValueKind.String ? digest.GetString() : null;
            if (bound is not null || bundle.Target == FrameworkTarget.Cyberpunk25)
            {
                if (!bundle.Ready || bundle.Target != FrameworkTarget.Cyberpunk25 ||
                    bound != bundle.ManifestSha256)
                    throw new InvalidDataException("MO2 prepared deployment belongs to a different package.");
                var compatibility = FrameworkPreflight.InspectMo2(selection.GameDirectory,
                    selection.CandidateSource, bundle.Target);
                if (!compatibility.Ready) throw new InvalidDataException(compatibility.Detail);
            }
        }
        // No capture is marked complete here. The timestamped folder is
        // temporary until the original collection path seals owner evidence.
        var id = prepared.SessionId;
        var game = Normalize(selection.GameDirectory);
        // Write the durable package identity before allocating its folder;
        // an interrupted allocation is still recoverable through RESTORE.
        Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
        var temp = Journal + ".tmp";
        var data = JsonSerializer.SerializeToNode(new
        {
            gameRoot = game, stage = "mo2-capture-attempt", sessionId = id,
            mo2Instance = Normalize(selection.InstanceDirectory), mo2Profile = selection.Profile,
            mo2Application = Normalize(selection.ApplicationDirectory),
            updatedUtc = DateTimeOffset.UtcNow
        })!.AsObject();
        BindTarget(data, preserveExisting: false, expectedBundle: bundle.Ready ? bundle : null);
        File.WriteAllText(temp, data.ToJsonString());
        File.Move(temp, Journal, overwrite: false);
        CollectedCaptureStore.CreateDatedSessionFolder(packageRoot, id, DateTimeOffset.Now, game);
    }

    // The caller must stop its frame writer and preserve any verified full
    // capture first. Rehydrate only the exact durable deployment identity,
    // including a reset interrupted between layer retirement and index release.
    public void ResetMo2AttemptForRestart(Mo2ProfileSelection selection)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Cyberpunk before resetting captures.");
        var identity = ReadMo2CaptureIdentity() ??
            throw new InvalidOperationException("No matching MO2 capture attempt.");
        var prepared = ResumeMo2CaptureForReset(selection) ??
            throw new InvalidOperationException("MO2 launch is not safely settled. Click RESTORE.");
        var saved = ReadCollected(identity.GameRoot, verifyHashes: true) ??
            throw new InvalidDataException("Capture index unavailable.");
        if (!saved.CollectionAttempted && saved.Cet is not null && saved.Redscript is not null)
            throw new InvalidOperationException("Complete native archives have not been sealed. Preserve them before resetting.");
        RequireSettledFrameDispatch(CollectedCaptureStore.SessionFolder(packageRoot, identity.SessionId));
        Mo2ProfilerOverlayBuilder.RetireForRestart(prepared, mo2LocalAppData);
        RetireMo2CaptureAttempt(identity.GameRoot, identity.SessionId);
    }

    private static void RequireSettledFrameDispatch(string folder)
    {
        var frameProof = Path.Combine(folder, "PresentMon", "PresentMon-controller.json");
        if (!File.Exists(frameProof)) return;
        using var proof = JsonDocument.Parse(File.ReadAllText(frameProof));
        if (proof.RootElement.TryGetProperty("pending", out var pending) &&
            pending.ValueKind == JsonValueKind.True)
            throw new InvalidOperationException("PresentMon startup is still unverified. Preserve this capture for recovery.");
    }

    // Only after the caller has retired the matching virtual deployment
    // and verified the frame writer stopped. Reuse the original uncollected
    // output policy; a collected/restored index is never removed.
    public void RetireMo2CaptureAttempt(string game, string expectedId)
    {
        if (!HasMo2CaptureAttempt || !HasSessionForGame(game) ||
            ReadRecoverySessionId(game) != expectedId)
            throw new InvalidOperationException("MO2 capture identity changed; preserve recovery evidence.");
        if (GameRunning())
            throw new InvalidOperationException("Close Cyberpunk before retiring captures.");
        var folder = CollectedCaptureStore.SessionFolder(packageRoot, expectedId);
        if (Directory.Exists(folder))
        {
            var index = CollectedCaptureStore.Read(packageRoot, game, expectedId, verifyHashes: true);
            // A frame request may have reached the elevated controller even
            // if its acknowledgement was lost. Its original result file is
            // replaced only after the controller has finished starting/stopping.
            RequireSettledFrameDispatch(folder);
            if (!index.CollectionAttempted && !index.Restored)
            {
                DiscardPendingStaging(expectedId);
                CollectedCaptureStore.DiscardUncollected(packageRoot, game, expectedId);
            }
        }
        File.Delete(Journal);
    }

    private bool OwnsSession(string game) =>
        string.Equals(JournalGame(), Normalize(game), StringComparison.OrdinalIgnoreCase);

    public bool HasCaptureAttempt(string game)
    {
        if (!HasRecoveryJournal || !OwnsSession(game)) return false;
        using var doc = JsonDocument.Parse(File.ReadAllText(Journal));
        return doc.RootElement.TryGetProperty("stage", out var stage) &&
            stage.ValueKind == JsonValueKind.String &&
            stage.GetString() == "capture-attempt";
    }

    // A new attempt uses a fresh identity, so a previous partial or complete
    // archive cannot accidentally qualify the next capture. Old evidence remains.
    public string BeginCaptureAttempt(string game, bool observedGameAlreadyRunning = false,
        LiveProfilerState? ownerBeforeCapture = null, string? preparedSessionId = null)
    {
        if (HasMo2CaptureAttempt)
            throw new InvalidOperationException("Use the MO2 capture provider for this session.");
        var gameRunning = GameRunning();
        if (gameRunning && !observedGameAlreadyRunning)
            throw new InvalidOperationException("Cyberpunk is running.");
        if (!HasRecoveryJournal || !OwnsSession(game) || !SessionTargetMatches(game))
            throw new InvalidOperationException("No matching GCO profiler installation or package target.");
        // The external-game branch is used only after WPF detected a fresh
        // stopped->running process transition and verified owner state.
        if (observedGameAlreadyRunning && !gameRunning)
            throw new InvalidOperationException("No running Cyberpunk process to attach.");
        if (HasCaptureAttempt(game))
        {
            var prior = ReadCollected(game);
            if (prior is not null && (!prior.CollectionAttempted || !prior.PresentMonStopVerified))
                throw new InvalidOperationException("Previous capture is still pending. Stop/collect or abandon its owned output first.");
        }
        var id = preparedSessionId ?? Guid.NewGuid().ToString("N");
        // During PresentMon restart, its ONE elevated controller stops the
        // old writer and starts the next one using a pre-provisioned CSV.
        // Only after safely retiring the old attempt may we bind this ID.
        if (preparedSessionId is null)
            CollectedCaptureStore.CreateDatedSessionFolder(
                packageRoot, id, DateTimeOffset.Now, game,
                ownerBeforeCapture?.CetCaptureReady == true,
                ownerBeforeCapture?.GrspCaptureReady == true);
        else
        {
            var folder = CollectedCaptureStore.SessionFolder(packageRoot, id);
            if (!File.Exists(Path.Combine(folder, "collection.json")))
                throw new InvalidDataException("Prepared capture identity lacks its durable index.");
            var prepared = CollectedCaptureStore.Read(packageRoot, game, id, verifyHashes: true);
            CollectedCaptureStore.RequirePackageIdentity(packageRoot, prepared, verifyGame: false);
            if (prepared.Cet is not null || prepared.Redscript is not null ||
                prepared.FrameTimeCsv is not null || prepared.CollectInvoked ||
                prepared.CollectionAttempted || prepared.Restored ||
                prepared.CetReadyBeforeAttempt != (ownerBeforeCapture?.CetCaptureReady == true) ||
                prepared.RedscriptReadyBeforeAttempt != (ownerBeforeCapture?.GrspCaptureReady == true))
                throw new InvalidDataException("Prepared capture identity or owner baseline changed.");
        }
        WriteJournal(game, "capture-attempt", id);
        return id;
    }

    // Owner-owned live files only: every new game run and explicit Restore
    // starts from an empty CET + GRSP recording state. Never call from a game
    // process or without an admitted GCO managed installation.
    public async Task<ProfilerWorkflowResult> ResetNativeOutputAsync(string game,
        CancellationToken token = default, Mo2ProfileSelection? mo2Selection = null)
    {
        if (HasMo2CaptureAttempt != (mo2Selection is not null))
            return new(false, "Use the matching capture provider for this session. No files changed.");
        if (GameRunning()) return new(false, "Close Cyberpunk before resetting captures.");
        if (!OwnsSession(game) || !SessionTargetMatches(game))
            return new(false, "GCO capture ownership or package target is not verified.");
        try
        {
            var source = mo2Selection is null ? default :
                Mo2CaptureFixture(game, mo2Selection, project: false);
            var ownerGame = mo2Selection is null ? game : source.Fixture;
            var state = await InspectAsync(ownerGame, token);
            if (!state.BothInstalled)
                return new(false, "Profiler ownership changed; preserve results and restore safely.");
            // Both owners get a reset attempt independently. One failed
            // command must never suppress the other owner's cleanup.
            var failures = new List<string>();
            foreach (var kind in new[] { BackendKind.Cet, BackendKind.Grsp })
            {
                try
                {
                    var result = await Run(kind, "discard-live", ownerGame, token);
                    if (!result.Ok) failures.Add(kind + ": " + result.Detail);
                }
                catch (Exception ex) { failures.Add(kind + ": " + ex.Message); }
            }
            var after = await InspectAsync(ownerGame, token);
            if (failures.Count != 0 || !after.BothInstalled || after.CetCaptureReady || after.GrspCaptureReady)
                return new(false, "Native capture reset incomplete: " +
                    string.Join("; ", failures) + ". START blocked until both owners are clean.");
            // A not-ready flag is not an empty directory: a failed discard
            // may leave partial output. Require both owner reset commands
            // and the verified installed/not-ready post-state.
            if (mo2Selection is not null) Mo2NativeOutputReset.Discard(source.Journal);
            return new(true, "Uncollected CET and REDscript native output reset.");
        }
        catch (Exception ex)
        {
            return new(false, "Native capture reset incomplete: " + ex.Message +
                ". Session journal preserved for recovery.");
        }
    }

    // Safe to run only after GCO's PresentMon was stopped/verified.
    // No file outside GCO/RESULTS is modified; native owner data remains
    // source-owned. The journal and the install/restore transaction survive.
    public bool AbandonCurrentUncollected(string game)
    {
        if (!HasRecoveryJournal || !OwnsSession(game) || !HasCaptureAttempt(game))
            return false;
        var id = SessionId();
        var state = CollectedCaptureStore.Read(packageRoot, game, id, verifyHashes: true);
        if (state.CollectionAttempted || state.Restored)
            return false; // incomplete/partially copied evidence stays abandonable
        // Pending controller dispatch is not safe to discard in Direct
        // either. The caller has already stopped the owned frame session.
        RequireSettledFrameDispatch(CollectedCaptureStore.SessionFolder(packageRoot, id));
        // Verify staging safety first; then remove the unsealed indexed
        // session and any GCO-private owner archives from the same attempt.
        DiscardPendingStaging(id);
        var discarded = CollectedCaptureStore.DiscardUncollected(packageRoot, game, id);
        WriteJournal(game, "both-installed");
        return discarded;
    }

    public CollectedCaptureIndex RecordCollectInvoked(string game, Mo2ProfileSelection? mo2Selection = null)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Cyberpunk before collecting.");
        if (mo2Selection is not null) Mo2CaptureFixture(game, mo2Selection, project: false);
        else if (!HasCaptureAttempt(game) || !SessionTargetMatches(game, verifyGame: false))
            throw new InvalidOperationException("No current capture attempt or package target.");
        var saved = CollectedCaptureStore.Read(packageRoot, game, SessionId(), verifyHashes: true);
        CollectedCaptureStore.RequirePackageIdentity(packageRoot, saved, verifyGame: false);
        return CollectedCaptureStore.MarkCollectInvoked(packageRoot, game, SessionId());
    }

    public CollectedCaptureIndex RecordCollectionAttempt(string game, bool presentMonStopped,
        Mo2ProfileSelection? mo2Selection = null)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Cyberpunk before collecting results.");
        if (mo2Selection is not null) Mo2CaptureFixture(game, mo2Selection, project: false);
        else if (!HasCaptureAttempt(game) || !SessionTargetMatches(game, verifyGame: false))
            throw new InvalidOperationException("A matching capture launch and package target have not been recorded.");
        var saved = CollectedCaptureStore.Read(packageRoot, game, SessionId(), verifyHashes: true);
        CollectedCaptureStore.RequirePackageIdentity(packageRoot, saved, verifyGame: false);
        return CollectedCaptureStore.MarkCollectionAttempted(packageRoot, game, SessionId(), presentMonStopped);
    }

    public async Task<ProfilerWorkflowResult> InstallAsync(string game, CancellationToken token = default)
    {
        if (GameRunning()) return new(false, "Close Cyberpunk before installing profilers.");
        var bundle = ComponentBundleVerifier.Inspect(packageRoot);
        if (!bundle.Ready) return new(false, bundle.Detail);
        var compatible = FrameworkPreflight.Inspect(game, bundle.Target);
        if (!compatible.Ready) return new(false, compatible.Detail);
        if (HasRecoveryJournal)
            return new(false, "A previous GCO profiler session requires collection/restoration before installing.");
        LiveProfilerState pre;
        try { pre = await InspectAsync(game, token); }
        catch (Exception ex) { return new(false, "Preflight status failed: " + ex.Message); }
        if (!pre.CleanForInstall)
            return new(false, $"Existing profiler state: CET={pre.Cet} (managed={pre.CetManaged}), GRSP={pre.Grsp} (managed={pre.GrspManaged}). No files changed.");

        try
        {
            // Journal exists BEFORE the first owned install, so interrupted
            // installations remain recoverable from the same portable package.
            WriteJournal(game, "install-started", expectedBundle: bundle);
            Require(await Run(BackendKind.Cet, "install", game, token));
            WriteJournal(game, "cet-installed");
            Require(await Run(BackendKind.Grsp, "install", game, token));
            WriteJournal(game, "owners-installed");
            var post = await InspectAsync(game, token);
            if (!post.BothInstalled)
                throw new InvalidOperationException($"Post-install identity failed: CET={post.Cet}, GRSP={post.Grsp}.");
            // The admitted baseline is frozen only after both owners prove
            // installed identity. Interrupted installs remain recovery-only.
            WriteJournal(game, "both-installed");
            return new(true, "CET and REDscript profiler installed and verified by owner status.");
        }
        catch (Exception ex)
        {
            // Restore only managed state discovered by the owners, not arbitrary files.
            var recovery = await RestoreOwnedAsync(game, CancellationToken.None, preserveIncompleteEvidence: false);
            return new(false, "Profiler installation failed: " + ex.Message + " " + recovery.Detail,
                RestoreVerified: recovery.RestoreVerified);
        }
    }

    public async Task<ProfilerWorkflowResult> RestoreOwnedAsync(string game, CancellationToken token = default,
        bool preserveIncompleteEvidence = false, bool pendingPresentMonStopped = true)
    {
        if (HasMo2CaptureAttempt)
            return new(false, "Use the MO2 capture provider for this session. No files changed.");
        if (GameRunning()) return new(false, "Close Cyberpunk before profiler restoration.");
        try
        {
            // A valid GCO journal pins the game root. Without one, the selected
            // game may still be restored if an authoritative owner marker exists.
            // Neither case authorizes GCO to restore or delete profiler files itself.
            var journalRoot = ReadRecoveryGameRoot();
            if (journalRoot is not null &&
                !string.Equals(journalRoot, Normalize(game), StringComparison.OrdinalIgnoreCase))
                return new(false, "Profiler session belongs to another game folder.");
            if (journalRoot is null && !HasOwnerRestoreState(game))
                return new(false, "No source-owner profiler installation found for this game.");
            // Explicit RESTORE forfeits temporary results independently of
            // whether either profiler can finish restoring original files.
            // Never delete a CSV while its elevated writer may still run.
            string? discardError = null;
            if (pendingPresentMonStopped && HasSessionForGame(game) && HasCaptureAttempt(game))
            {
                try { AbandonCurrentUncollected(game); }
                catch (Exception ex) { discardError = ex.Message; }
            }
            // Always attempt BOTH owner restores. A damaged status journal or
            // failure in one owner must never prevent restoring the other.
            // The only success authority is the independently re-inspected
            // original game state after both operations.
            LiveProfilerState? before = null;
            try { before = await InspectAsync(game, token); }
            catch { /* owner restore runs even if status parsing fails */ }
            string? evidenceFolder = null;
            string? evidenceWarning = null;
            if (preserveIncompleteEvidence && before is { BothCaptured: false })
            {
                try
                {
                    var snapshot = ProfilerCrashEvidence.Preserve(packageRoot, game);
                    evidenceFolder = snapshot.Folder;
                }
                catch (Exception ex)
                {
                    evidenceWarning = "Diagnostic snapshot failed: " + ex.Message;
                }
            }
            var problems = new List<string>();
            foreach (var kind in new[] { BackendKind.Grsp, BackendKind.Cet })
            {
                // Attempt each owner unconditionally. A damaged or incomplete
                // installation may report unmanaged/invalid during pre-status.
                try
                {
                    var result = await Run(kind, "restore", game, token);
                    if (!result.Ok)
                        problems.Add(kind + ": " + result.Detail);
                }
                catch (Exception ex)
                {
                    problems.Add(kind + ": " + ex.Message);
                }
            }
            LiveProfilerState after;
            try { after = await InspectAsync(game, token); }
            catch (Exception ex)
            {
                return new(false, "RECOVERY REQUIRED: Restore attempted for both profilers. " +
                    "Original file verification unavailable: " + ex.Message +
                    ". Retry Restore; journal preserved.");
            }
            if (!after.CleanForInstall)
                return new(false, "RECOVERY REQUIRED: Original files not fully restored. " +
                    $"CET={after.Cet}; REDscript={after.Grsp}. " +
                    string.Join("; ", problems) + " Retry Restore; journal preserved.");
            // A manager might report an error after successfully restoring its
            // files. A clean authoritative post-state takes precedence.
            if (!pendingPresentMonStopped)
                return new(false,
                    "Original profiler files restored. PresentMon shutdown is not verified; " +
                    "retry RESTORE to finish capture cleanup. Recovery journal preserved.");
            if (discardError is not null)
                return new(false,
                    "Original profiler files restored. Temporary capture cleanup needs retry: " +
                    discardError + ". Recovery journal preserved.");
            File.Delete(Journal);
            return new(true, "Both owners verified restoration of original game state." +
                (evidenceFolder is null ? "" : " Diagnostics preserved at: " + evidenceFolder) +
                (evidenceWarning is null ? "" : " WARNING: " + evidenceWarning),
                RestoreVerified: true);
        }
        catch (Exception ex)
        {
            return new(false, "RECOVERY REQUIRED: " + ex.Message +
                " Keep the portable package and use the owner restore commands.");
        }
    }

    // Collection never restores; source-owner archives remain untouched.
    public async Task<ProfilerWorkflowResult> CollectResultsAsync(string game, CancellationToken token = default,
        Mo2ProfileSelection? mo2Selection = null)
    {
        if (HasMo2CaptureAttempt != (mo2Selection is not null))
            return new(false, "Use the matching capture provider for this session. No files changed.");
        if (GameRunning()) return new(false, "Close Cyberpunk before collecting.");
        if (!OwnsSession(game) || !SessionTargetMatches(game, verifyGame: false))
            return new(false, "No matching GCO session or package target. Keep the original GCO package and click RESTORE if needed. No files changed.");
        var id = SessionId();
        var saved = CollectedCaptureStore.Read(packageRoot, game, id, verifyHashes: true);
        CollectedCaptureStore.RequirePackageIdentity(packageRoot, saved, verifyGame: false);
        LiveProfilerState state;
        var ownerGame = game;
        try
        {
            if (mo2Selection is not null)
                ownerGame = Mo2CaptureFixture(game, mo2Selection, project: true).Fixture;
            state = await InspectAsync(ownerGame, token);
        }
        catch (Exception ex) { return new(false, "Owner capture status unavailable: " + ex.Message); }
        var stagedCet = StagedArchive(id, BackendKind.Cet);
        var stagedRed = StagedArchive(id, BackendKind.Grsp);
        var ready = CaptureAdmissionPolicy.AvailableNativeCaptures(
            state, saved, stagedCet is not null, stagedRed is not null);
        if (!ready.Cet || !ready.Redscript)
            return new(false, "CET " + (ready.Cet ? "READY" : "MISSING") +
                " | REDscript " + (ready.Redscript ? "READY" : "MISSING") +
                ". Both completed F11 captures are required.");

        try
        {
            // A crash between a successful hash-indexed copy and temporary
            // archive retirement leaves an already-collected owner and its
            // exact source archive in GCO staging. Retire that duplicate on
            // retry, but never delete a different source or another session.
            if (saved.Cet is not null && stagedCet is not null)
            {
                if (!string.Equals(Path.GetFullPath(saved.Cet.SourceArchive),
                    Path.GetFullPath(stagedCet), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("CET staging no longer matches the indexed capture.");
                RetireStagedArchive(id, BackendKind.Cet, stagedCet);
            }
            if (saved.Redscript is not null && stagedRed is not null)
            {
                if (!string.Equals(Path.GetFullPath(saved.Redscript.SourceArchive),
                    Path.GetFullPath(stagedRed), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("REDscript staging no longer matches the indexed capture.");
                RetireStagedArchive(id, BackendKind.Grsp, stagedRed);
            }

            // The owner status is only a Boolean: if native results were
            // already ready before this launch, that old result cannot be
            // attributed to this attempt. Do not collect/admit it under a
            // new GCO identity without source-owner proof of a fresh capture.
            if ((state.CetCaptureReady || stagedCet is not null) &&
                saved.Cet is null && !saved.CetReadyBeforeAttempt)
            {
                var archive = stagedCet;
                if (archive is null)
                {
                    var c = Require(await Run(BackendKind.Cet, "collect", ownerGame, token));
                    archive = c.ArchivePath;
                }
                saved = CollectedCaptureStore.CopyOwner(packageRoot, game, id,
                    BackendKind.Cet, archive);
                RetireStagedArchive(id, BackendKind.Cet, archive);
            }
            if ((state.GrspCaptureReady || stagedRed is not null) &&
                saved.Redscript is null && !saved.RedscriptReadyBeforeAttempt)
            {
                var archive = stagedRed;
                if (archive is null)
                {
                    var g = Require(await Run(BackendKind.Grsp, "collect", ownerGame, token));
                    archive = g.ArchivePath;
                }
                saved = CollectedCaptureStore.CopyOwner(packageRoot, game, id,
                    BackendKind.Grsp, archive);
                RetireStagedArchive(id, BackendKind.Grsp, archive);
            }
            // Only finish Collect with two complete verified owner copies.
            // Cleanup of failed attempts belongs to the one-shot GUI action.
            if (saved.Cet is null || saved.Redscript is null)
                return new(false, "One owner archive is missing; native collection incomplete.");
            var reset = await ResetNativeOutputAsync(game, token, mo2Selection);
            if (!reset.Ok) throw new InvalidOperationException(reset.Detail);
        }
        catch (Exception ex)
        {
            return new(false, "Collection incomplete: " + ex.Message +
                ". Previously copied results remain in RESULTS; profilers are still installed.",
                saved.Cet is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"CET"),
                saved.Redscript is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"REDscript"));
        }

        var staleNotice = (saved.CetReadyBeforeAttempt
                ? " CET had pre-existing native results; excluded from this attempt."
                : "") +
            (saved.RedscriptReadyBeforeAttempt
                ? " REDscript had pre-existing native results; excluded from this attempt."
                : "");
        return new(saved.Cet is not null && saved.Redscript is not null, "Collected " +            (saved.Cet is null ? "no CET" : "CET") + " / " +
            (saved.Redscript is null ? "no REDscript" : "REDscript") +
            (mo2Selection is null
                ? ". Original game files are still instrumented until Continue or explicit Restore."
                : ". Profilers remain prepared until Continue or explicit Restore.") +
            staleNotice,
            saved.Cet is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"CET"),
            saved.Redscript is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"REDscript"),
            CaptureVerified: saved.Cet is not null && saved.Redscript is not null, RestoreVerified: false);
    }

    public async Task<ProfilerWorkflowResult> ContinueAsync(string game,
        bool skipCet, bool skipRedscript, bool skipFrameTime,
        CancellationToken token = default, Mo2ProfileSelection? mo2Selection = null)
    {
        if (HasMo2CaptureAttempt != (mo2Selection is not null))
            return new(false, "Use the matching capture provider for this session. No files changed.");
        if (GameRunning()) return new(false, "Close Cyberpunk before restoring.");
        if (!OwnsSession(game) || !SessionTargetMatches(game, verifyGame: false))
            return new(false, "No matching GCO session or package target. Use the original capture package; RESTORE remains available.");
        var id = SessionId();
        CollectedCaptureIndex saved;
        try
        {
            saved = CollectedCaptureStore.Read(packageRoot, game, id, verifyHashes: true);
            CollectedCaptureStore.RequirePackageIdentity(packageRoot, saved, verifyGame: false);
        }
        catch (Exception ex) { return new(false, "Saved collection verification failed: " + ex.Message); }
        if (!CaptureAdmissionPolicy.CanContinue(saved, presentMonStopped: true))
            return new(false, "Both current-attempt G-CET and G-REDscript profiler results are required before CONTINUE.");
        // The external ETW collector must be stopped at Collect, not during
        // the native-owner restoration transition.
        if (File.Exists(Path.Combine(packageRoot, "RESULTS", "GCO-current-PresentMon.txt")))
            return new(false, "PresentMon is not yet collected. Use COLLECT RESULTS to stop it first.");
        if (skipCet || skipRedscript || (saved.FrameTimeCsv is null && !skipFrameTime))
            return new(false, "Native captures cannot be skipped; missing frame data must be recorded.");
        Mo2CaptureIdentity? mo2Identity = null;
        try
        {
            if (mo2Selection is not null)
            {
                mo2Identity = ReadMo2CaptureIdentity();
                if (mo2Identity is null || !mo2Identity.Matches(mo2Selection))
                    throw new InvalidDataException("Selected MO2 capture identity changed.");
                Mo2ProfilerOverlayBuilder.RestoreCollectedDeployment(mo2Identity, mo2LocalAppData);
            }
            else
            {
                var state = await InspectAsync(game, token);
                if ((state.CetCaptureReady && saved.Cet is null) ||
                (state.GrspCaptureReady && saved.Redscript is null))
                    return new(false, "A completed native capture remains uncollected. Collect results first.");
            }
        }
        catch (Exception ex) { return new(false, "Cannot verify native restoration: " + ex.Message); }

        if (mo2Identity is null)
        {
            var restored = await RestoreOwnedAsync(game, CancellationToken.None,
                preserveIncompleteEvidence: false);
            if (!restored.RestoreVerified) return restored;
            CollectedCaptureStore.MarkRestored(packageRoot, saved,
                skipCet, skipRedscript, skipFrameTime);
        }
        else
        {
            // Seal the restored source binding before releasing the recovery
            // journal. A crash cannot silently convert an MO2 capture to Direct.
            CollectedCaptureStore.MarkRestored(packageRoot, saved,
                skipCet, skipRedscript, skipFrameTime, mo2Identity);
            RetireMo2CaptureAttempt(game, id);
        }
        return new(true, "Original profiler files restored. Results retained under " +
            CollectedCaptureStore.SessionFolder(packageRoot, id),
            saved.Cet is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"CET"),
            saved.Redscript is null ? null : CollectedCaptureStore.DomainFolder(packageRoot,id,"REDscript"),
            CaptureVerified: true, RestoreVerified: true);
    }


}
