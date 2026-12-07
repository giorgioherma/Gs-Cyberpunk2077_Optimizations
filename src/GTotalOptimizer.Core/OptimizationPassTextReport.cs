using System.Text;
using System.Text.Json;

namespace GTotalOptimizer.Core;

// A readable projection of the same ownership manifest, not another generator.
internal static class OptimizationPassTextReport
{
    internal static string Render(JsonElement data, string archive)
    {
        var b = new StringBuilder();
        string Text(JsonElement row, string key) =>
            row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                ? (value.GetString() ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim() : "";
        int Count(JsonElement row, string key) =>
            row.TryGetProperty(key, out var value) && value.TryGetInt32(out int n) ? n : 0;
        JsonElement[] Rows(string key) =>
            data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Array
                ? value.EnumerateArray().ToArray() : [];
        string Label(string value) => string.IsNullOrWhiteSpace(value) ? "(not specified)" : value;
        string OwnerLabel(string owner) => owner is "G-Controller" or "G-GC" ? "Bundled support modules" : Label(owner);
        string Reason(string value) => value.Length > 0 && value.All(c => char.IsUpper(c) || char.IsDigit(c) || c == '_')
            ? value.Replace('_', ' ').ToLowerInvariant() : Label(value);
        b.AppendLine("GCO — Optimization pass");
        b.AppendLine(archive);
        b.AppendLine("Capture: " + Text(data, "captureSession"));
        b.AppendLine("Destination: " + Text(data, "deploymentTarget"));
        b.AppendLine(Text(data, "installRecommendation"));
        b.AppendLine("Prepared only; no game files have been installed or changed by generation.");
        var companions = Rows("companionArchives");
        if (companions.Length > 0)
            b.AppendLine("Companion archive(s): " + string.Join(", ", companions.Select(x => x.GetString())));
        b.AppendLine();
        b.AppendLine("Whole pass: " + Count(data, "cetTransforms") + " CET transforms; " +
            Count(data, "redscriptEdits") + " REDscript edits.");
        var files = Rows("files");
        b.AppendLine("Prepared payload — " + files.Length + " file(s) in this archive");
        foreach (var group in files.GroupBy(x => OwnerLabel(Text(x, "owner")), StringComparer.OrdinalIgnoreCase)
                     .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            int added = group.Count(x => Text(x, "originalSha256") == "");
            int same = group.Count(x => Text(x, "originalSha256") != "" &&
                Text(x, "originalSha256").Equals(Text(x, "optimizedSha256"), StringComparison.OrdinalIgnoreCase));
            b.AppendLine($"  {group.Key}: {group.Count()} file(s) — {added} new, {group.Count()-added-same} replacement, {same} unchanged support");
        }
        var cetMods = Rows("cetOptimizedMods");
        if (cetMods.Length > 0)
            b.AppendLine("CET mods changed (whole pass): " + string.Join(", ", cetMods.Select(x => x.GetString())));
        if (data.TryGetProperty("hotscenesEnglishOnly", out var hotscenes))
            b.AppendLine("Hotscenes English-only edits: " + Count(hotscenes, "appliedEdits"));
        var rules = Rows("redscriptAppliedRules");
        if (rules.Length > 0)
        {
            b.AppendLine();
            b.AppendLine("REDscript rules applied (whole pass)");
            foreach (var rule in rules)
                b.AppendLine($"  {Text(rule, "id")}: {Count(rule, "rewrittenExpressions")} rewrites, {Count(rule, "newFiles")} new files, {Count(rule, "composedFiles")} composed files");
        }
        var omitted = Rows("identicalFrameworkFilesOmitted");
        b.AppendLine();
        b.AppendLine("Already-current frameworks (whole pass)");
        if (omitted.Length == 0) b.AppendLine("  No identical framework files omitted.");
        foreach (var group in omitted.GroupBy(x => Label(Text(x, "owner")), StringComparer.OrdinalIgnoreCase)
                     .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            b.AppendLine($"  {group.Key}: {group.Count()} identical file(s) kept installed.");
        b.AppendLine();
        b.AppendLine("Not applied (whole pass)");
        var cet = Rows("cetSkipDetails");
        var red = Rows("redscriptSkippedRules");
        b.AppendLine($"  CET: {Count(data, "cetSkippedCount")} recorded skip(s).");
        foreach (var group in cet.GroupBy(x => (Owner: Label(Text(x, "owner")),
                     Category: Label(Text(x, "category")), Reason: Reason(Text(x, "reason"))))
                     .OrderBy(x => x.Key.Owner, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Key.Category))
            b.AppendLine($"    {group.Key.Owner} [{group.Key.Category}] ×{group.Count()}: {group.Key.Reason}");
        b.AppendLine($"  REDscript: {red.Length} rule skip record(s).");
        foreach (var item in red)
            b.AppendLine($"    {Text(item, "id")} ({Count(item, "eligibleCandidates")} candidate(s)): {Reason(Text(item, "reason"))}");
        var excluded = Rows("excludedOwners");
        if (excluded.Length > 0)
            b.AppendLine("  Excluded owners: " + string.Join(", ", excluded.Select(x => x.GetString())));
        int deferred = Count(data, "redscriptDeferredCollisions");
        if (deferred > 0)
            b.AppendLine($"  Deferred REDscript collisions: {deferred}; see ownership JSON for details.");
        b.AppendLine();
        b.AppendLine("Verification: ZIP and ownership inventory validated. Live gameplay and local SCC compilation are not claimed.");
        b.AppendLine("Keep the ownership JSON for exact paths, reasons, hashes and rollback evidence.");
        return b.ToString();
    }
}
