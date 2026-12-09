using System.Text.RegularExpressions;

namespace GCETRuntimeProfiler.Core.Services;

internal static partial class SemanticInjectors
{
    private static SemanticInjectionResult ApplyAppearanceMenuPresetTimer(SemanticPatchContext context)
    {
        var file=context.FindFile("init.lua",
            "AMM.Props.presetLoadInProgress",
            "Util:FreezePlayer()");
        var text=file.Text.Replace("\r\n","\n",StringComparison.Ordinal);
        const string marker="__gcetAmmPresetTimerV1";
        const string legacyCleanup = "Util:RemovePlayerEffects()";
        // Identify the cleanup inside the preset timer, not arbitrary calls
        // elsewhere in AMM. Both generations preserve their own cleanup API.
        var cleanupPattern = @"(?m)^[ \t]*AMM\.Props\.presetLoadInProgress\s*=\s*false[ \t]*\n[ \t]*(?<cleanup>Util:RemovePlayerEffects\(\)|Util:ReleasePlayer\(['""]props_preset['""]\))[ \t]*(?=\n|$)";
        var cleanupMatches = Regex.Matches(text, cleanupPattern, RegexOptions.CultureInvariant);
        if (cleanupMatches.Count != 1)
            throw new InvalidOperationException("AMM preset cleanup source changed or ambiguous.");
        var matchedCleanup = cleanupMatches[0].Groups["cleanup"].Value;
        var cleanup = matchedCleanup.StartsWith("Util:ReleasePlayer(", StringComparison.Ordinal)
            ? matchedCleanup : legacyCleanup;
        if (cleanup != legacyCleanup)
        {
            // The currently required owner-specific release must have a
            // real implementation in AMM's own utility module.
            var util = context.FindFile("Modules/util.lua",
                "function Util:ReleasePlayer(owner)", "Util.playerHolders[owner] = nil",
                "function Util:HoldPlayer(owner)", "applyHolds(held, frozen)");
            if (!util.Text.Contains("if not Util.playerHolders[owner] then return end",
                    StringComparison.Ordinal))
                throw new InvalidOperationException("AMM owner-specific player release source changed.");
        }
        if(text.Contains(marker,StringComparison.Ordinal))
        {
            if(text.Split("-- __gcetAmmPresetTimerV1",StringSplitOptions.None).Length!=2 ||
               !text.Contains("AMM.__gcetPresetTimerTicket == ticket",StringComparison.Ordinal) ||
               !text.Contains("if not AMM.__gcetPresetTimerArmed then",StringComparison.Ordinal) ||
               !text.Contains("AMM.__gcetPresetTimerArmed = true",StringComparison.Ordinal) ||
               !text.Contains("AMM.__gcetPresetTimerTicket = ticket",StringComparison.Ordinal) ||
               !text.Contains("Cron.After(5, function()",StringComparison.Ordinal) ||
               !text.Contains("AMM.Props.presetLoadInProgress = false",StringComparison.Ordinal) ||
               !text.Contains(cleanup,StringComparison.Ordinal) ||
               !text.Contains("AMM.__gcetPresetTimerArmed = false",StringComparison.Ordinal))
                throw new InvalidOperationException("Partial AMM preset timer state.");
            return SemanticInjectionResult.Skip("AMM preset one-shot timer already installed.");
        }
        string old=
            "\t\t\t\tif AMM.Props.presetLoadInProgress then\n" +
            "\t\t\t\t\tUtil:FreezePlayer()\n\n" +
            "\t\t\t\t\tCron.After(5, function()\n" +
            "\t\t\t\t\t\tAMM.Props.presetLoadInProgress = false\n" +
            "\t\t\t\t\t\t" + cleanup + "\n" +
            "\t\t\t\t\tend)\n" +
            "\t\t\t\tend";
        string updated=
            "\t\t\t\t-- "+marker+": one completion callback per preset-load cycle.\n" +
            "\t\t\t\tif AMM.Props.presetLoadInProgress then\n" +
            "\t\t\t\t\tUtil:FreezePlayer()\n" +
            "\t\t\t\t\tif not AMM.__gcetPresetTimerArmed then\n" +
            "\t\t\t\t\t\tlocal ticket = (AMM.__gcetPresetTimerTicket or 0) + 1\n" +
            "\t\t\t\t\t\tAMM.__gcetPresetTimerTicket = ticket\n" +
            "\t\t\t\t\t\tAMM.__gcetPresetTimerArmed = true\n" +
            "\t\t\t\t\t\tCron.After(5, function()\n" +
            "\t\t\t\t\t\t\tif AMM.__gcetPresetTimerArmed and AMM.__gcetPresetTimerTicket == ticket then\n" +
            "\t\t\t\t\t\t\t\tAMM.__gcetPresetTimerArmed = false\n" +
            "\t\t\t\t\t\t\t\tAMM.Props.presetLoadInProgress = false\n" +
            "\t\t\t\t\t\t\t\t" + cleanup + "\n" +
            "\t\t\t\t\t\t\tend\n" +
            "\t\t\t\t\t\tend)\n" +
            "\t\t\t\t\tend\n" +
            "\t\t\t\telse\n" +
            "\t\t\t\t\tAMM.__gcetPresetTimerArmed = false\n" +
            "\t\t\t\tend";
        // Whitespace differences (including trailing tabs in the current
        // author release) are not a release selector. Require the exact
        // unique freeze/timer/release statement sequence.
        text=RegexReplaceOnce(text,
            @"(?m)^[ \t]*" + BuildFlexibleLiteralPattern(old.Trim()) + @"[ \t]*(?=\n|$)",
            updated, "AMM preset freeze/release source");
        if(file.Text.Contains("\r\n",StringComparison.Ordinal))
            text=text.Replace("\n","\r\n",StringComparison.Ordinal);
        context.Write(file,text);
        return SemanticInjectionResult.Success(
            "Original every-frame FreezePlayer maintained; completion timer " +
            "only once per preset-load cycle with generation-token guard against " +
            "stale callbacks after cancellation/restart.");
    }
}
