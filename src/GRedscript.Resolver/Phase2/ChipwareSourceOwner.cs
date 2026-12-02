namespace GRedscript.Resolver.Phase2;

/// <summary>
/// Current extracted ChipwareExpansion and historical zzy_bChipwareExpansion
/// are the same source owner family. Names only delimit ownership; each
/// generator must still prove the actual annotated methods and control flow.
/// Resolve the real owner path once and never write to a historical directory.
/// </summary>
internal static class ChipwareSourceOwner
{
    internal const string Historical = "zzy_bChipwareExpansion";
    internal const string Current = "ChipwareExpansion";
    internal const string AcceptedOwners = Historical + "|" + Current;

    internal static string[] Roots(string scripts) =>
        Directory.EnumerateDirectories(scripts, "*", SearchOption.AllDirectories)
            .Where(p => Path.GetFileName(p).Equals(Historical, StringComparison.OrdinalIgnoreCase) ||
                        Path.GetFileName(p).Equals(Current, StringComparison.OrdinalIgnoreCase))
            .Where(p => Directory.EnumerateFiles(p, "*.reds", SearchOption.AllDirectories).Any())
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();

    internal static string HelperRelativePath(string scripts, string owner) =>
        "r6/scripts/" + Path.GetRelativePath(scripts, owner).Replace('\\', '/') +
        "/chipsScripts/GRedHotpathCache.reds";

    // Locate the actual installed or staged definition, including a manually
    // relocated helper. The caller validates its ABI before emitting edits.
    internal static string[] HelperPaths(string scripts, string owner, string? overlay)
    {
        string prefix = "r6/scripts/" + Path.GetRelativePath(scripts, owner).Replace('\\', '/') + "/";
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFiles(owner, "*.reds", SearchOption.AllDirectories))
            paths.Add("r6/scripts/" + Path.GetRelativePath(scripts, f).Replace('\\', '/'));
        if (overlay is not null)
        {
            string root = Path.Combine(overlay, prefix.Replace('/', Path.DirectorySeparatorChar));
            if (Directory.Exists(root))
                foreach (var f in Directory.EnumerateFiles(root, "*.reds", SearchOption.AllDirectories))
                    paths.Add(Path.GetRelativePath(overlay, f).Replace('\\', '/'));
        }
        return paths.Where(rel =>
        {
            string live = Path.Combine(scripts, rel["r6/scripts/".Length..].Replace('/', Path.DirectorySeparatorChar));
            string? staged = overlay is null ? null : Path.Combine(overlay, rel.Replace('/', Path.DirectorySeparatorChar));
            string effective = staged is not null && File.Exists(staged) ? staged : live;
            if ((File.GetAttributes(effective) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("CHIPWARE_HELPER_SOURCE_LINK_UNSAFE");
            var tokens = SourceAdmission.ReadTokens(File.ReadAllText(effective));
            return Enumerable.Range(0, Math.Max(0, tokens.Count - 1)).Any(i =>
                tokens[i].Value == "class" && tokens[i + 1].Value == "GRedChipwareHotpathCache");
        }).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
