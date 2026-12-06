using GTotalOptimizer.Core;
using GRedscript.Resolver;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

internal static class Cp25SemanticReplacementReplay
{
    // Private disposable CI fixtures only. Same Page 2 services and admission
    // gates as WPF; no simulated Resolver, altered capture verification or UI automation.
    internal static async Task RunAsync(string package, string game, string id, string output)
    {
        // Keep stage/type diagnostics source-free even for exceptions that do
        // not use a fixed diagnostic code. Never publish raw exception text.
        string stage = "CAPTURE_ADMISSION";
        try
        {
        var cetFolder = CollectedCaptureStore.DomainFolder(package, id, "CET");
        var redFolder = CollectedCaptureStore.DomainFolder(package, id, "REDscript");
        if (!Directory.Exists(cetFolder) || !Directory.Exists(redFolder))
            throw new InvalidDataException("GCO_REPLAY_CAPTURE_DOMAIN_LAYOUT");
        var captured = CollectedCaptureStore.ReadRestored(package, game, id);
        Console.WriteLine("REPLAY_STAGE_OK CAPTURE_ADMISSION");
        stage = "SOURCE_SNAPSHOT";
        if (captured.Mo2Source is not null || captured.TargetGame != "2.5")
            throw new InvalidDataException("GCO_REPLAY_WRONG_TARGET");
        var session = CollectedCaptureStore.SessionFolder(package, id);
        if (File.ReadAllText(Path.Combine(session, "G-CET", "CaptureTitle.txt")).Trim()
                != "CI_SYNTHETIC_SEMANTIC_REPLAY")
            throw new InvalidDataException("GCO_REPLAY_NOT_SYNTHETIC_FIXTURE");
        var plan = Path.Combine(session, "REDscript_GenerationPlan.json");
        var sourceBefore = Snapshot(game);
        var captureBefore = Snapshot(session);
        stage = "CET_ANALYZE";
        var cet = await new CetReadOnlyAnalysisService().AnalyzeAsync(package, game, id);
        // Match the WPF Analyze publication protocol: build a fresh plan
        // and atomically replace the previous derived plan on repeat.
        Console.WriteLine("REPLAY_STAGE_OK CET_ANALYZE");
        stage = "RED_PLAN";
        var tempPlan = Path.Combine(session, "REDscript_GenerationPlan." + Guid.NewGuid().ToString("N") + ".tmp");
        RedscriptGenerationPlan.Document red;
        try
        {
            red = RedscriptGenerationPlan.Create(game, tempPlan);
            File.Move(tempPlan, plan, overwrite: true);
        }
        finally { if (File.Exists(tempPlan)) File.Delete(tempPlan); }
        Console.WriteLine("REPLAY_STAGE_OK RED_PLAN");
        stage = "AVAILABILITY";
        var combined = new CombinedOptimizationPassService();
        var available = await combined.InspectAvailableAsync(package, game, id);
        Console.WriteLine("REPLAY_STAGE_OK AVAILABILITY");
        stage = "ANALYZE_IMMUTABILITY";
        CheckUnchanged(sourceBefore, game, "GCO_REPLAY_ANALYZE_MUTATED_GAME");
        CheckCapture(captureBefore, session);
        var result = new Dictionary<string, object?> {
            ["syntheticCapture"] = true, ["gameplayValidated"] = false,
            ["cet"] = cet, ["redPlan"] = red, ["availability"] = available
        };
        // Exercise Generate even if Analyze reports no work: the only acceptable
        // no-op is the production NoNewOptimizationsException, with no ZIP.
        var existing = Directory.Exists(Path.Combine(package, "generated_optimizations"))
            ? Snapshot(Path.Combine(package, "generated_optimizations")) : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            stage = "COMBINED_GENERATE";
            var pass = await combined.GenerateAsync(package, game, id);
            Console.WriteLine("REPLAY_STAGE_OK COMBINED_GENERATE");
            stage = "OUTPUT_VALIDATION";
            if (!available.HasNewOptimizations || pass.DirectZipPath is not null ||
                pass.CetTransforms != available.CetOptimizationTransforms ||
                pass.RedscriptEdits != available.RedscriptEdits ||
                CombinedPassOutputInspector.Validate(pass.ZipPath) != pass.GeneratedFiles)
                throw new InvalidDataException("GCO_REPLAY_PREVIEW_GENERATION_MISMATCH");
            using var sidecar = JsonDocument.Parse(File.ReadAllText(pass.ZipPath + ".ownership.json"));
            var files = sidecar.RootElement.GetProperty("files").EnumerateArray().ToArray();
            using var zip = ZipFile.OpenRead(pass.ZipPath);
            if (files.Length != zip.Entries.Count)
                throw new InvalidDataException("GCO_REPLAY_OWNERSHIP_COUNT");
            foreach (var file in files)
            {
                var path = file.GetProperty("path").GetString()!;
                var entry = zip.GetEntry(path) ?? throw new InvalidDataException("GCO_REPLAY_OWNERSHIP_PATH");
                using var stream = entry.Open();
                if (!HashEquals(Convert.ToHexString(SHA256.HashData(stream)),
                    file.GetProperty("optimizedSha256").GetString()))
                    throw new InvalidDataException("GCO_REPLAY_OUTPUT_HASH");
                sourceBefore.TryGetValue(path, out var old);
                if (!HashEquals(old, file.GetProperty("originalSha256").GetString()))
                    throw new InvalidDataException("GCO_REPLAY_ROLLBACK_HASH");
            }
            result["pass"] = pass;
        }
        catch (NoNewOptimizationsException)
        {
            if (available.HasNewOptimizations)
                throw new InvalidDataException("GCO_REPLAY_FALSE_NO_OP");
            var folder = Path.Combine(package, "generated_optimizations");
            if (Directory.Exists(folder))
                CheckUnchanged(existing, folder, "GCO_REPLAY_NO_OP_PUBLISHED");
            result["pass"] = null;
        }
        stage = "FINAL_IMMUTABILITY";
        CheckUnchanged(sourceBefore, game, "GCO_REPLAY_GENERATE_MUTATED_GAME");
        CheckCapture(captureBefore, session);
        _ = CollectedCaptureStore.ReadRestored(package, game, id);
        File.WriteAllText(output, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("PASS actual Page 2 synthetic replay: Analyze, availability, Generate, ownership, capture and original source immutability");
        }
        catch (Exception ex)
        {
            var methods = new System.Diagnostics.StackTrace(ex, false).GetFrames()
                .Select(frame => frame.GetMethod())
                .Where(m => m?.DeclaringType?.FullName is string name &&
                    (name.StartsWith("GTotalOptimizer.", StringComparison.Ordinal) ||
                     name.StartsWith("GRedscript.", StringComparison.Ordinal) ||
                     name.StartsWith("Cp25SemanticReplacementReplay", StringComparison.Ordinal)))
                .Take(6).Select(m => m!.DeclaringType!.FullName + "." + m.Name);
            string fixedReason = ex.Message switch
            {
                "Capture package target or manifest identity changed; preserve the capture and restore owners if necessary." => "PACKAGE_IDENTITY",
                "Capture game executable no longer matches the supported CP2.5 build." => "GAME_IDENTITY",
                "REDscript Resolver rejected the indexed F11 capture or live source." => "RED_CAPTURE_OR_SOURCE_REFUSED",
                "CET source/capture identity contract changed; refuse unsupported claims." => "CET_SOURCE_CAPTURE_IDENTITY",
                _ when ex.Message.StartsWith("Collected evidence is missing or modified:", StringComparison.Ordinal) => "COLLECTED_EVIDENCE_MISSING_OR_MODIFIED",
                _ when ex.Message.StartsWith("CET reporter failed", StringComparison.Ordinal) => "CET_REPORTER_FAILED",
                _ when ex.Message.StartsWith("CET Resolver failed", StringComparison.Ordinal) => "CET_RESOLVER_FAILED",
                _ when ex.Message.StartsWith("CET pass generator failed", StringComparison.Ordinal) => "CET_GENERATOR_FAILED",
                _ => "SEE_FIXED_CODES"
            };
            Console.Error.WriteLine("REPLAY_STAGE_FAILURE " + stage + " " + ex.GetType().Name +
                " " + fixedReason + " " + string.Join("|", methods));
            throw;
        }
    }

    private static bool HashEquals(string? a, string? b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static Dictionary<string, string> Snapshot(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(root, file).Replace('\\', '/'),
                file => { using var stream = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(stream)); },
                StringComparer.OrdinalIgnoreCase);
    private static void CheckUnchanged(Dictionary<string, string> before, string root, string error)
    {
        var after = Snapshot(root);
        if (before.Count != after.Count || before.Any(x => !after.TryGetValue(x.Key, out var now) || !HashEquals(x.Value, now)))
            throw new InvalidDataException(error);
    }
    private static void CheckCapture(Dictionary<string, string> before, string session)
    {
        foreach (var file in before.Where(x => x.Key != "REDscript_GenerationPlan.json"))
        {
            using var stream = File.OpenRead(Path.Combine(session, file.Key));
            if (!HashEquals(file.Value, Convert.ToHexString(SHA256.HashData(stream))))
                throw new InvalidDataException("GCO_REPLAY_CAPTURE_MUTATED");
        }
    }
}
