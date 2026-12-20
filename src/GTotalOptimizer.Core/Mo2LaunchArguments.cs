namespace GTotalOptimizer.Core;

public static class Mo2LaunchArguments
{
    // MO2 2.5.2's "-i" with an empty value is a query command that exits.
    // Portable instances use MO2's current-instance/portable-lock behavior;
    // global instances can be selected explicitly by their standard instance name.
    public static IReadOnlyList<string> For(Mo2Location location)
    {
        if (!location.HasConfiguration || string.IsNullOrWhiteSpace(location.InstanceFolder))
            throw new ArgumentException("A verified MO2 instance is required.", nameof(location));

        return location.IsPortable
            ? Array.Empty<string>()
            : new[] { "-i", Path.GetFileName(location.InstanceFolder) };
    }
}
