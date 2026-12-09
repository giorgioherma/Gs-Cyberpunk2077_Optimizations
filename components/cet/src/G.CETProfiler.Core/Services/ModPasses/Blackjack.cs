using System.Text;
using System.Text.RegularExpressions;

namespace GCETRuntimeProfiler.Core.Services;

// Mod-owned source transformations. Shared proof/replace helpers remain in SemanticInjectors.cs.
internal static partial class SemanticInjectors
{
    private static SemanticInjectionResult ApplyBlackjack(
        SemanticPatchContext context)
    {
        var init = context.FindFile(
            "init.lua",
            "SpotManager.update",
            "Cron.Update",
            "BlackjackMainMenu.Update");

        // The current author moved the active-seat proof to the required
        // SpotManager module and moved both Cron ticks into this callback.
        // Never install the legacy gate in front of those author timers.
        if (IsBlackjackCurrentTimerLayout(init.Text))
            return ApplyBlackjackCurrentTimerLayout(context, init.Text);

        // Preserve the original rule's exact legacy proof and transform.
        if (!init.Text.Contains("SpotManager.IsPlayerInSpot", StringComparison.Ordinal))
            throw new InvalidOperationException("Blackjack legacy active-seat or current timer layout unproven.");

        var opening = FindOnUpdateOpening(init.Text, "dt");
        var initText = ReplaceOnce(
            init.Text,
            opening,
            "local __gcetBlackjackIdleElapsed = 0.0\n\n" +
            opening +
            "    local __gcetFrameDt = math.max(tonumber(dt) or 0.0, 0.0)\n" +
            "    if not SpotManager.IsPlayerInSpot() then\n" +
            "        __gcetBlackjackIdleElapsed = __gcetBlackjackIdleElapsed + __gcetFrameDt\n" +
            "        if __gcetBlackjackIdleElapsed < 0.05 then return end\n" +
            "        dt = __gcetBlackjackIdleElapsed\n" +
            "        __gcetBlackjackIdleElapsed = 0.0\n" +
            "    else\n" +
            "        __gcetBlackjackIdleElapsed = 0.0\n" +
            "    end\n",
            "Blackjack active/idle runtime gate");
        context.Write(init, initText);

        ApplyVisibleSpotMappinPrefilter(
            context,
            "SpotManager.lua",
            "blackjack");

        return SemanticInjectionResult.Success(
            "Preserved frame cadence while seated at blackjack, reduced idle/proximity runtime to 20 Hz with accumulated delta, and rejected global mappin callbacks when no blackjack prompt is visible.");
    }

    private static bool IsBlackjackCurrentTimerLayout(string source)
    {
        // This is a layout witness only. The injector below proves the
        // callback and the active-seat producer before staging any change.
        return Regex.IsMatch(source,
            @"(?m)^[ \t]*Cron\.Update\(dt\)[ \t]*(?:--[^\r\n]*)?\r?\n[ \t]*Cron\.Update\(dt\)",
            RegexOptions.CultureInvariant);
    }

    private static SemanticInjectionResult ApplyBlackjackCurrentTimerLayout(
        SemanticPatchContext context, string source)
    {
        var init = context.FindFile("init.lua", "SpotManager.update", "BlackjackMainMenu.Update");
        var spot = context.FindFile("SpotManager.lua",
            "function SpotManager.IsPlayerInSpot()", "SpotManager.activeSpotID",
            "BaseMappinBaseController", "UpdateRootState", "spot_showingInteractUI");
        var binding = new Regex(
            @"(?m)^[ \t]*local[ \t]+SpotManager[ \t]*=[ \t]*require\s*\(\s*['""]SpotManager\.lua['""]\s*\)[ \t]*(?:--[^\r\n]*)?(?=\r?$)",
            RegexOptions.CultureInvariant);
        if (binding.Matches(source).Count != 1 ||
            !spot.RelativeFile.EndsWith("/SpotManager.lua", StringComparison.OrdinalIgnoreCase) ||
            Regex.Matches(spot.Text,
                @"(?m)^[ \t]*" + BuildFlexibleLiteralPattern(
                    "function SpotManager.IsPlayerInSpot()\nreturn SpotManager.activeSpotID ~= nil\nend") +
                @"[ \t]*(?=\r?$)", RegexOptions.CultureInvariant).Count != 1 ||
            !spot.Text.Contains("SpotManager.playerCacheTimer = Cron.Every(0.05, updatePlayerCache)", StringComparison.Ordinal) ||
            !spot.Text.Contains("SpotManager.uiUpdateTimer = Cron.Every(0.1,", StringComparison.Ordinal))
            throw new InvalidOperationException("Blackjack current required active-seat/timer producer changed.");

        // Prove a single callback opening through the author timer/camera
        // prelude. Leave those operations per frame and in original order.
        var callback = new Regex(
            @"(?m)^(?<opening>[ \t]*(?:registerForEvent|registerRuntimeEvent|__gcetRegisterEvent_\d+)\s*\(\s*['""]onUpdate['""]\s*,\s*function\s*\(\s*dt\s*\)[ \t]*\r?\n)" +
            @"(?<prelude>[ \t]*if\s+not\s+inMenu\s+and\s+inGame\s+then[ \t]*\r?\n" +
            @"[ \t]*Cron\.Update\(dt\)[ \t]*(?:--[^\r\n]*)?\r?\n" +
            @"[ \t]*Cron\.Update\(dt\)[ \t]*(?:--[^\r\n]*)?\r?\n" +
            @"[ \t]*SpotManager\.update\(dt\)[ \t]*(?:--[^\r\n]*)?\r?\n" +
            @"[ \t]*updateForcedCamera\(\)[ \t]*(?:--[^\r\n]*)?\r?\n)" +
            @"(?<indent>[ \t]*)(?=CardEngine\.update\(dt\))",
            RegexOptions.CultureInvariant);
        var matches = callback.Matches(source);
        if (matches.Count != 1 ||
            !source.Contains("TableManager.isDealerSpawned(tableID)", StringComparison.Ordinal) ||
            source.Contains("__gcetBlackjackIdleElapsed", StringComparison.Ordinal))
            throw new InvalidOperationException("Blackjack current gameplay callback changed or ambiguous.");
        var m = matches[0];
        var nl = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string i = m.Groups["indent"].Value;
        string gate = string.Join(nl, new[] {
            i + "local __gcetFrameDt = math.max(tonumber(dt) or 0.0, 0.0)",
            i + "if not SpotManager.IsPlayerInSpot() then",
            i + "    __gcetBlackjackIdleElapsed = __gcetBlackjackIdleElapsed + __gcetFrameDt",
            i + "    if __gcetBlackjackIdleElapsed < 0.05 then return end",
            i + "    dt = __gcetBlackjackIdleElapsed",
            i + "    __gcetBlackjackIdleElapsed = 0.0",
            i + "else",
            i + "    __gcetBlackjackIdleElapsed = 0.0",
            i + "end", "" });
        var rewritten = source.Insert(m.Groups["indent"].Index, gate);
        rewritten = rewritten.Insert(m.Groups["prelude"].Index,
            "    if inMenu or not inGame then __gcetBlackjackIdleElapsed = 0.0 end" + nl);
        rewritten = rewritten.Insert(m.Index,
            "local __gcetBlackjackIdleElapsed = 0.0" + nl);

        // Verify the visible-prompt producer/use in the author's actual
        // observer before using the existing shared prefilter.
        var prompt = new Regex(
            @"(?m)^[ \t]*if\s+Vector4\.Distance\(worldPosition,\s*spotObj\.mappin_worldPosition\)\s*<\s*0\.05\s+and\s+spotObj\.spot_showingInteractUI\s+then",
            RegexOptions.CultureInvariant);
        if (prompt.Matches(spot.Text).Count != 1)
            throw new InvalidOperationException("Blackjack current visible-prompt source changed.");
        ApplyVisibleSpotMappinPrefilter(context, "SpotManager.lua", "blackjack");
        context.Write(init, rewritten);
        return SemanticInjectionResult.Success(
            "Blackjack current layout: retained both author Cron ticks and camera updates every frame; gated the remaining inactive runtime to 20 Hz and prefiltered global mappins. Active table play stays frame responsive.");
    }

}
