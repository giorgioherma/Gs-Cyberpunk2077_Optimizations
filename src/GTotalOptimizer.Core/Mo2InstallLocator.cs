namespace GTotalOptimizer.Core;

public sealed record Mo2Location(
    bool HasInstallation, bool HasConfiguration, string? InstanceFolder,
    bool IsPortable, IReadOnlyList<string> InstanceChoices, string Detail);

// The user picks one MO2 installation folder. A portable INI lives there;
// instance-mode INIs normally live under %LOCALAPPDATA%\ModOrganizer\<instance>.
// Retain the normal portable default, but an explicitly chosen global instance
// takes precedence when MO2 permits switching. Global INI and data root are
// independent; Mo2SourceInspector resolves the latter from the selected INI.
public static class Mo2InstallLocator
{
    public static Mo2Location Inspect(string? installation, string? chosenInstance = null,
        string? localAppData = null)
    {
        if (string.IsNullOrWhiteSpace(installation))
            return Empty("Select the MO2 folder (containing ModOrganizer.exe).");
        try
        {
            var folder = Path.GetFullPath(installation.Trim().Trim('"'));
            if (!Directory.Exists(folder))
                return Empty("Selected MO2 folder does not exist.");

            bool portable = File.Exists(Path.Combine(folder, "ModOrganizer.ini"));
            // MO2 2.5.2 InstanceManager::allowedToChangeInstance honors
            // portable.txt; never advertise a global launch that MO2 forces
            // back to portable. A configuration-only folder retains its
            // existing portable discovery behavior.
            if (portable && (File.Exists(Path.Combine(folder, "portable.txt")) ||
                             !File.Exists(Path.Combine(folder, "ModOrganizer.exe"))))
                return new(true, true, folder, true, [folder],
                    "Portable MO2 configuration found.");

            if (!File.Exists(Path.Combine(folder, "ModOrganizer.exe")))
                return Empty("Select the MO2 application directory or a portable MO2 folder.");

            var appData = localAppData ??
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var store = Path.Combine(appData, "ModOrganizer");
            var candidates = Directory.Exists(store)
                ? Directory.EnumerateDirectories(store)
                    .Where(path => File.Exists(Path.Combine(path, "ModOrganizer.ini")))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray()
                : [];
            if (portable && !candidates.Contains(folder, StringComparer.OrdinalIgnoreCase))
                candidates = candidates.Prepend(folder).ToArray();
            // Only the chosen application and Windows' standard global
            // instance store are launchable through MO2's instance selector.
            // Never append a manually supplied INI location that VERIFY cannot launch.
            string? specified = string.IsNullOrWhiteSpace(chosenInstance)
                ? null : Path.GetFullPath(chosenInstance.Trim().Trim('"'));
            if (candidates.Length == 0)
                return new(true, false, null, false, [],
                    "No MO2 instance found. Create a portable or global instance in MO2, then click REFRESH.");

            // A previously chosen instance is valid only if still present in the candidate set.
            var selected = candidates.FirstOrDefault(path => string.Equals(
                path, specified, StringComparison.OrdinalIgnoreCase));
            if (selected is null && specified is null && portable)
                selected = folder;
            if (selected is null && specified is null && candidates.Length == 1)
                selected = candidates[0];

            if (selected is null)
                return new(true, false, null, false, candidates,
                    specified is not null
                        ? "Saved MO2 instance unavailable. Select a listed instance, then click VERIFY."
                        : "Multiple MO2 instances found. Select the instance used for Cyberpunk, then click VERIFY.");
            bool selectedPortable = portable && string.Equals(selected, folder, StringComparison.OrdinalIgnoreCase);
            return new(true, true, selected, selectedPortable, candidates,
                selectedPortable ? "Portable MO2 configuration found." :
                    "MO2 instance configuration located: " + Path.GetFileName(selected));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Empty("Could not inspect the MO2 folder: " + ex.Message);
        }
    }

    private static Mo2Location Empty(string detail) =>
        new(false, false, null, false, [], detail);
}
