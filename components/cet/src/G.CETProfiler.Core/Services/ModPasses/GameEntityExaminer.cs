using System.Text;
using System.Text.RegularExpressions;

namespace GCETRuntimeProfiler.Core.Services;

// Mod-owned source transformations. Shared proof/replace helpers remain in SemanticInjectors.cs.
internal static partial class SemanticInjectors
{
    private static SemanticInjectionResult ApplyGameEntityExaminer(
        SemanticPatchContext context)
    {
        var file = context.FindFile(
            "init.lua",
            "GetComponentClosestToCrosshair",
            "Cron.Update(delta)");

        if (IsExaminerCurrentLayout(file.Text))
            return ApplyExaminerCurrentLayout(context, file.Text);

        // Older supported sources use the original cached-target hotkeys
        // and autoFreeze/buttonsOn activity signals.
        file = context.FindFile("init.lua", "settings.autoFreeze",
            "GetComponentClosestToCrosshair", "Cron.Update(delta)");

        var opening = "__gcetRegisterEvent_125('onUpdate', function(delta)\n";
        if (!file.Text.Contains(opening, StringComparison.Ordinal))
            opening = FindOnUpdateOpening(file.Text, "delta");

        var text = ReplaceOnce(
            file.Text,
            opening,
            "local __gcetExaminerScanElapsed = 0.0\n\n" + opening,
            "GameEntityExaminerTool onUpdate opening");

        var boundary =
            "    if rcEnt and not rcEnt:IsVehicleRemoteControlled() then\n" +
            "        rcEnt = nil\n" +
            "    end\n" +
            "    if settings.autoFreeze == true then\n";

        var gatedBoundary =
            "    if rcEnt and not rcEnt:IsVehicleRemoteControlled() then\n" +
            "        rcEnt = nil\n" +
            "    end\n" +
            "    local __gcetScanActive = settings.autoFreeze == true\n" +
            "        or settings.buttonsOn == true\n" +
            "        or settings.highlightEnts == true\n" +
            "        or cetopen == true\n" +
            "    -- Entity-target hotkeys consume the cached ent/entID even with the\n" +
            "    -- overlay/scanner hidden, so the dormant lane must keep a low-rate\n" +
            "    -- target refresh instead of going fully asleep.\n" +
            "    __gcetExaminerScanElapsed = __gcetExaminerScanElapsed + delta\n" +
            "    local __gcetScanInterval = __gcetScanActive and (1 / 30) or 0.20\n" +
            "    if __gcetExaminerScanElapsed < __gcetScanInterval then return end\n" +
            "    delta = __gcetExaminerScanElapsed\n" +
            "    __gcetExaminerScanElapsed = 0.0\n" +
            "    if settings.autoFreeze == true then\n";

        text = ReplaceOnce(
            text,
            boundary,
            gatedBoundary,
            "GameEntityExaminerTool active scan boundary");
        context.Write(file, text);

        return SemanticInjectionResult.Success(
            "Kept Cron and remote-control vehicle following frame-responsive; scanner/entity examination reconciles at 30 Hz while active and retains a 5 Hz dormant target-refresh lane for hotkey correctness.");
    }


    private static bool IsExaminerCurrentLayout(string source) =>
        source.Contains("local function GetCrosshairEntity()", StringComparison.Ordinal) &&
        source.Contains("local function updateTargetData(target)", StringComparison.Ordinal) &&
        source.Contains("function DrawOverlay()", StringComparison.Ordinal);

    private static SemanticInjectionResult ApplyExaminerCurrentLayout(
        SemanticPatchContext context, string source)
    {
        var file = context.FindFile("init.lua", "GetComponentClosestToCrosshair",
            "local function GetCrosshairEntity()", "local function updateTargetData(target)");
        // Current direct-target hotkeys must remain independent of paced
        // scan data. Prove the actual overlay signals and hotkey consumers.
        foreach (var witness in new[] {
            "local keyopen = false", "local cetopen = false",
            "if not keyopen and not cetopen then return end",
            "keyopen = not keyopen", "cetopen = true", "cetopen = false",
            "mountVehicle(GetCrosshairEntity())", "claimVehicle(GetCrosshairEntity())",
            "updateTargetData(target)", "exportEntityData(target)" })
            if (!source.Contains(witness, StringComparison.Ordinal))
                throw new InvalidOperationException("Examiner current activity/target consumer changed: " + witness);

        var callback = new Regex(
            @"(?m)^(?<opening>[ \t]*(?:registerForEvent|registerRuntimeEvent|__gcetRegisterEvent_\d+)\s*\(\s*['""]onUpdate['""]\s*,\s*function\s*\(\s*delta\s*\)[ \t]*\r?\n)" +
            @"(?<body>[\s\S]*?)^end[ \t]*\)[ \t]*(?:--[^\r\n]*)?(?=\r?\n|\z)",
            RegexOptions.CultureInvariant);
        var matches = callback.Matches(source);
        if (matches.Count != 1 || source.Contains("__gcetExaminerScanElapsed", StringComparison.Ordinal))
            throw new InvalidOperationException("Examiner current onUpdate boundary changed or ambiguous.");
        var m = matches[0]; var body = m.Groups["body"];
        foreach (var witness in new[] { "Cron.Update(delta)", "tpFacility:Teleport(player, pos, rot)",
                                       "releaseRemoteControl()", "rcEnt:IsVehicleRemoteControlled()" })
            if (!body.Value.Contains(witness, StringComparison.Ordinal))
                throw new InvalidOperationException("Examiner current realtime prelude changed: " + witness);

        // Anchor the entire expensive tail including the lifecycle guard
        // and original target-loss/highlight behavior. Do not move Cron,
        // native vehicle follow, initialization, or pregame cleanup.
        const string stockTail = """
local systemRequests = Game.GetSystemRequestsHandler()
if not systemRequests or systemRequests:IsPreGame() then
    if ent then resetData(false) end
    return
end

local target = GetCrosshairEntity()
if not target then
    if ent then
        ent = nil
        entType = nil
        cancelHighlight()
    end
    return
end

updateTargetData(target)

if ent ~= lastTargetEntity or entType ~= lastTargetType or entRecord ~= lastTargetRecord then
    lastTargetEntity = ent
    lastTargetType = entType
    lastTargetRecord = entRecord
    updateHighlight()
elseif settings.highlightEnts then
    updateHighlight()
end
""";
        // Use the existing authoritative provider verifier. Generic finalization
        // may move the accessor into an owned worker instead of an inline
        // helper; its exact fallback and export must still be proven.
        var systemRequestsGetter = PassGeneratorService.ComposedSharedProviderCall(
            context, file, "SYSTEM_REQUESTS_HANDLER");
        var composedTail = stockTail.Trim().Replace("Game.GetSystemRequestsHandler()",
            systemRequestsGetter, StringComparison.Ordinal);
        var tail = new Regex(@"(?m)^[ \t]*" +
            BuildFlexibleLiteralPattern(composedTail) +
            @"[ \t]*(?=\r?$)", RegexOptions.CultureInvariant);
        if (tail.Matches(body.Value).Count != 1)
            throw new InvalidOperationException("Examiner current crosshair scan/lifecycle tail changed.");
        // Insert only before the unique target scan, retaining the actual
        // author tail (including custom formatting and native getter aliases).
        var nl = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        const string reset = "__gcetExaminerScanElapsed = 0.20; __gcetExaminerScanActive = nil";
        var rewritten = RegexReplaceOnce(body.Value,
            @"(?m)^(?<indent>[ \t]*)if not GetGameInstance\(\) or not player or not modEnabled then return end[ \t]*(?=\r?$)",
            "${indent}if not GetGameInstance() or not player or not modEnabled then " + reset + "; return end",
            "Examiner current unavailable-player reset");
        rewritten = RegexReplaceOnce(rewritten,
            @"(?m)^(?<indent>[ \t]*)if ent then resetData\(false\) end[ \t]*(?=\r?$)",
            "${indent}" + reset + nl + "${indent}if ent then resetData(false) end",
            "Examiner current pregame reset");
        var gate = string.Join(nl, new[] {
            "    local __gcetScanActive = keyopen or cetopen or settings.highlightEnts",
            "    local __gcetScanInterval = __gcetScanActive and (1 / 30) or 0.20",
            "    if __gcetExaminerScanActive ~= __gcetScanActive then",
            "        __gcetExaminerScanElapsed = __gcetScanInterval",
            "        __gcetExaminerScanActive = __gcetScanActive",
            "    end",
            "    __gcetExaminerScanElapsed = __gcetExaminerScanElapsed + delta",
            "    if __gcetExaminerScanElapsed < __gcetScanInterval then return end",
            "    __gcetExaminerScanElapsed = 0.0",
            "" });
        var targetLine = new Regex(@"(?m)^[ \t]*local target = GetCrosshairEntity\(\)[ \t]*(?=\r?$)",
            RegexOptions.CultureInvariant);
        if (targetLine.Matches(rewritten).Count != 1)
            throw new InvalidOperationException("Examiner current target scan is ambiguous.");
        rewritten = rewritten.Insert(targetLine.Match(rewritten).Index, gate);
        var result = source[..body.Index] + rewritten + source[(body.Index + body.Length)..];
        result = result.Insert(m.Index,
            "local __gcetExaminerScanElapsed = 0.20" + nl +
            "local __gcetExaminerScanActive = nil" + nl);
        context.Write(file, result);
        return SemanticInjectionResult.Success(
            "Examiner current layout: retained realtime Cron, remote control and lifecycle cleanup; paced the crosshair scan at 5 Hz dormant and 30 Hz active, refreshing immediately on activity change. Direct target hotkeys remain unchanged.");
    }

}
