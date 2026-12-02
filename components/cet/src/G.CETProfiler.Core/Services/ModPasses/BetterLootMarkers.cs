using System.Text.RegularExpressions;

namespace GCETRuntimeProfiler.Core.Services;

// Same approved operations, recognized against live source. No game-version,
// release hash or author-file replacement is used by production generation.
internal static partial class SemanticInjectors
{
    private static SemanticInjectionResult ApplyBetterLootMarkers(
        SemanticPatchContext context)
    {
        var file = context.FindFile("init.lua",
            "BetterLootMarkers.ImmersiveMode.Tick",
            "BetterLootMarkers.ImmersiveMode.Init",
            "BetterLootMarkers.Settings");
        var immersive = context.FindFile("Modules/ImmersiveMode.lua",
            "function ImmersiveMode.Tick", "BetterLootMarkers.Settings.immersiveMode");
        // Skipping the call is equivalent only if the real Tick returns
        // before any state mutation or engine read while disabled.
        var tickGuard = BlmPattern("""
            function ImmersiveMode.Tick(dt)
                if not BetterLootMarkers.Settings.immersiveMode then
                    return
                end
            """);
        if (Regex.Matches(immersive.Text, @"(?m)^[ \t]*" + tickGuard).Count != 1 ||
            Regex.Matches(immersive.Text, @"\bfunction\s+ImmersiveMode\.Tick\s*\(").Count != 1)
            throw new InvalidOperationException("BetterLootMarkers Tick off-state behavior is no longer proven.");

        const string opening = @"(?m)^(?<indent>[ \t]*)(?:registerForEvent|registerRuntimeEvent|__gcetRegisterEvent_\d+)\s*\(\s*['""]onUpdate['""]\s*,\s*function\s*\(\s*dt\s*\)\s*\r?\n";
        const string closing = @"[ \t]*\r?\n\k<indent>end\s*\)";
        const string call = @"BetterLootMarkers\.ImmersiveMode\.Tick\s*\(\s*dt\s*\)";
        var plain = Regex.Matches(file.Text, opening + @"(?<body>[ \t]+" + call + ")" + closing);
        var gated = Regex.Matches(file.Text, opening +
            @"[ \t]+if\s+BetterLootMarkers\.Settings\.immersiveMode\s+then\s+" +
            call + @"\s+end" + closing);
        if (plain.Count == 0 && gated.Count == 1)
            return SemanticInjectionResult.Skip("Source-proven BetterLootMarkers off-state gate already complete.");
        if (plain.Count != 1 || gated.Count != 0)
            throw new InvalidOperationException("BetterLootMarkers onUpdate wrapper is absent, ambiguous or changed.");

        var body = plain[0].Groups["body"];
        var indent = Regex.Match(body.Value, @"^[ \t]*").Value;
        var nl = file.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var text = file.Text[..body.Index] + indent +
            "if BetterLootMarkers.Settings.immersiveMode then" + nl +
            "    " + body.Value + nl + indent + "end" +
            file.Text[(body.Index + body.Length)..];
        context.Write(file, text);
        return SemanticInjectionResult.Success(
            "Preserved enabled Tick cadence and author lifecycle; bypassed the proven disabled no-op.");
    }

    private static string BlmPattern(string code) =>
        BuildFlexibleLiteralPattern(code.Trim());

    private const string BlmScore = """
        function BetterLootMarkers.GetItemScore(itemData)
            if itemData.isIconic then
                return BetterLootMarkers.ItemTypes.Qualities.Iconic
            end
            local qualityValue = itemData.quality and itemData.quality.value
            return BetterLootMarkers.ItemTypes.Qualities[qualityValue] or -1
        end
        """;

    private const string BlmLegacyReads = """
        function BetterLootMarkers.ResolveHighestQualityByCategory(itemList)
            local categories = {}
            for _, item in ipairs(itemList) do
                local quality = RPGManager.GetItemDataQuality(item)
                local category = BetterLootMarkers.GetLootCategoryForItem(item)
        """;

    private const string BlmProtectedReads = """
        function BetterLootMarkers.ResolveHighestQualityByCategory(itemList)
            local categories = {}
            for _, item in ipairs(itemList) do
                local quality = Utils.TryValue("RPGManager.GetItemDataQuality", function()
                    return RPGManager.GetItemDataQuality(item)
                end)
                local category = BetterLootMarkers.GetLootCategoryForItem(item)
                local isIconic = Utils.TryValue("RPGManager.IsItemIconic", function()
                    return RPGManager.IsItemIconic(item)
                end)
        """;

    private const string BlmStockBody = """
        local newItem = {
            quality = quality,
            isIconic = ICONIC_EXPRESSION,
        }
        if categories[category] == nil then
            categories[category] = newItem
            categories[category].count = 1
        else
            categories[category].count = categories[category].count + 1
            local currentScore = BetterLootMarkers.GetItemScore(categories[category])
            local newScore = BetterLootMarkers.GetItemScore(newItem)
            if newScore > currentScore then
                local count = categories[category].count
                categories[category] = newItem
                categories[category].count = count
            end
        end
        """;

    private const string BlmOptimizedBody = """
        local iconic = ICONIC_EXPRESSION
        local current = categories[category]
        if current == nil then
            categories[category] = { quality = quality, isIconic = iconic, count = 1 }
        else
            current.count = current.count + 1
            local currentScore = BetterLootMarkers.GetItemScore(current)
            local newScore
            if iconic then
                newScore = BetterLootMarkers.ItemTypes.Qualities.Iconic
            else
                local qualityValue = quality and quality.value
                newScore = BetterLootMarkers.ItemTypes.Qualities[qualityValue] or -1
            end
            if newScore > currentScore then
                categories[category] = { quality = quality, isIconic = iconic, count = current.count }
            end
        end
        """;

    private static MatchCollection BlmCategoryMatches(
        string text, string reads, string body) =>
        Regex.Matches(text, @"(?m)^[ \t]*" + BlmPattern(reads) +
            @"[ \t]*\r?\n(?:[ \t]*--[^\r\n]*\r?\n)*" +
            @"(?<indent>[ \t]*)(?<body>" + BlmPattern(body) + ")" +
            @"\s+end\s+return\s+categories\s+end\b",
            RegexOptions.CultureInvariant);

    private static SemanticInjectionResult ApplyBetterLootMarkersCategoryAllocation(SemanticPatchContext context)
    {
        var file = context.FindFile("init.lua",
            "BetterLootMarkers.ResolveHighestQualityByCategory",
            "BetterLootMarkers.GetItemScore", "RPGManager.IsItemIconic");
        // Inlining the score is safe only when the actual helper still has
        // the proven quality, iconic and missing-value behavior. Its name
        // or a historical marker alone is not sufficient.
        if (Regex.Matches(file.Text, @"(?m)^[ \t]*" + BlmPattern(BlmScore)).Count != 1 ||
            Regex.Matches(file.Text, @"\bfunction\s+BetterLootMarkers\.GetItemScore\s*\(").Count != 1 ||
            Regex.Matches(file.Text, @"\bfunction\s+BetterLootMarkers\.ResolveHighestQualityByCategory\s*\(").Count != 1)
            throw new InvalidOperationException("BetterLootMarkers category scoring helper changed or is ambiguous.");

        var pending = new List<(Match Match, string Body)>();
        var complete = 0;
        // These describe proven operation shapes, not a particular release.
        // Leave protected reads, error reporting, their order and the
        // author's false normalization in place. Never call the native
        // IsItemIconic API a second time for the protected-read shape.
        foreach (var (reads, iconic) in new[] {
            (BlmLegacyReads, "RPGManager.IsItemIconic(item)"),
            (BlmProtectedReads, "isIconic or false")
        })
        {
            var body = BlmOptimizedBody.Replace("ICONIC_EXPRESSION", iconic, StringComparison.Ordinal);
            var original = BlmStockBody.Replace("ICONIC_EXPRESSION", iconic, StringComparison.Ordinal);
            foreach (Match match in BlmCategoryMatches(file.Text, reads, original))
                pending.Add((match, body));
            complete += BlmCategoryMatches(file.Text, reads, body).Count;
        }
        if (pending.Count == 0 && complete == 1)
            return SemanticInjectionResult.Skip("Source-proven BetterLootMarkers category allocation already complete.");
        if (pending.Count != 1 || complete != 0)
            throw new InvalidOperationException("BetterLootMarkers category winner/count source no longer uniquely matches.");

        var (proof, replacement) = pending[0];
        var span = proof.Groups["body"];
        var indent = proof.Groups["indent"].Value;
        var nl = file.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        // Replace only the redundant summary allocation; all other source,
        // including new API protection and unrelated changes, survives.
        var formatted = string.Join(nl + indent, replacement.Replace("\r\n", "\n").Split('\n'));
        context.Write(file, file.Text[..span.Index] + formatted +
            file.Text[(span.Index + span.Length)..]);
        return SemanticInjectionResult.Success(
            "Retained protected/native item reads, fallback values, count and strict winner ordering; allocated summaries only for first/new-best items.");
    }
}
