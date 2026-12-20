using GTotalOptimizer.Core;

internal static class Mo2ProfileSelectionTests
{
    internal static void RunMixedLayouts()
    {
        string home = Path.Combine(Path.GetTempPath(), "gco-mo2-layout-" + Guid.NewGuid().ToString("N"));
        try
        {
            string app = Path.Combine(home, "MO2");
            string local = Path.Combine(home, "AppData", "Local");
            string global = Path.Combine(local, "ModOrganizer", "Cyberpunk 2077 2.5");
            string data = Path.Combine(home, "relocated data", "CP25");
            string game = Path.Combine(home, "game");
            static void Put(string path, string content)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, content);
            }
            static void Check(bool ok, string detail)
            {
                if (!ok) throw new InvalidDataException("MO2_MIXED_LAYOUT: " + detail);
            }
            Put(Path.Combine(app, "ModOrganizer.exe"), "fixture");
            Put(Path.Combine(app, "ModOrganizer.ini"), "[Settings]\nselected_profile=Legacy\n");
            Put(Path.Combine(app, "profiles", "Legacy", "modlist.txt"), "+Legacy\n");
            Put(Path.Combine(app, "mods", "Legacy", "r6", "scripts", "Legacy.reds"), "legacy");
            Put(Path.Combine(global, "ModOrganizer.ini"),
                "[Settings]\nbase_directory=" + data.Replace('\\', '/') +
                "\nmod_directory=%BASE_DIR%/mods\nprofiles_directory=%BASE_DIR%/profiles\n" +
                "overwrite_directory=%BASE_DIR%/overwrite\nselected_profile=Smoke\n");
            Put(Path.Combine(data, "profiles", "Smoke", "modlist.txt"), "+Smoke\n");
            Put(Path.Combine(data, "mods", "Smoke", "r6", "scripts", "Smoke.reds"), "smoke");
            Directory.CreateDirectory(Path.Combine(data, "overwrite"));
            Put(Path.Combine(game, "bin", "x64", "Cyberpunk2077.exe"), "inert fixture");
            var both = Mo2InstallLocator.Inspect(app, localAppData: local);
            Check(both.IsPortable && both.InstanceFolder == app &&
                both.InstanceChoices.Count == 2 && both.InstanceChoices.Contains(global),
                "existing portable default hid the global instance");
            var portableLaunch = Mo2LaunchArguments.For(both);
            Check(portableLaunch.Count == 0,
                "portable launch passed empty -i, which makes MO2 query and exit instead of opening");
            var chosen = Mo2InstallLocator.Inspect(app, global, local);
            Check(chosen.HasConfiguration && !chosen.IsPortable && chosen.InstanceFolder == global,
                "explicit global selection fell back to portable");
            var globalLaunch = Mo2LaunchArguments.For(chosen);
            Check(globalLaunch.SequenceEqual(new[] { "-i", Path.GetFileName(global) }),
                "global launch did not explicitly select its instance name");
            var selected = Mo2SourceInspector.Discover(chosen.InstanceFolder);
            Check(selected.Recognized && selected.ModsDirectory == Path.Combine(data, "mods") &&
                selected.ProfilesDirectory == Path.Combine(data, "profiles") &&
                selected.OverwriteDirectory == Path.Combine(data, "overwrite") &&
                selected.PreferredProfile == "Smoke", "relocated base did not resolve from the selected global INI");
            var profile = Mo2ProfileSelectionService.Inspect(app, global, "Smoke", game, local);
            Check(profile.Recognized && profile.InstanceDirectory == global &&
                profile.CandidateSource?.Winner("r6/scripts/Smoke.reds") ==
                    Path.Combine(data, "mods", "Smoke", "r6", "scripts", "Smoke.reds") &&
                profile.CandidateSource?.Winner("r6/scripts/Legacy.reds") is null,
                "global effective source mixed with the portable profile");
            var portable = Mo2ProfileSelectionService.Inspect(app, app, "Legacy", game, local);
            Check(portable.Recognized && portable.InstanceDirectory == app &&
                portable.CandidateSource?.Winner("r6/scripts/Legacy.reds") is not null &&
                portable.CandidateSource?.Winner("r6/scripts/Smoke.reds") is null,
                "switching back selected global data");
            string outside = Path.Combine(home, "unsupported manual instance");
            Put(Path.Combine(outside, "ModOrganizer.ini"), "[Settings]\nselected_profile=Smoke\n");
            var unavailable = Mo2InstallLocator.Inspect(app, outside, local);
            Check(!unavailable.HasConfiguration && unavailable.InstanceFolder is null &&
                unavailable.InstanceChoices.Count == 2 && !unavailable.InstanceChoices.Contains(outside) &&
                unavailable.Detail.Contains("Select a listed instance"),
                "manual INI outside the standard instance store was advertised as launchable");
            // An explicit upstream portable lock is not permission to launch
            // a global instance. The startup controller compares exact paths.
            Put(Path.Combine(app, "portable.txt"), "");
            var locked = Mo2InstallLocator.Inspect(app, global, local);
            Check(locked.IsPortable && locked.InstanceFolder == app &&
                locked.InstanceChoices.Count == 1, "portable lock advertised an impossible global launch");
            File.Delete(Path.Combine(app, "portable.txt"));
            File.Delete(Path.Combine(app, "ModOrganizer.ini"));
            var globalOnly = Mo2InstallLocator.Inspect(app, localAppData: local);
            Check(globalOnly.HasConfiguration && !globalOnly.IsPortable && globalOnly.InstanceFolder == global,
                "ordinary single global instance regressed");
            var stale = Mo2InstallLocator.Inspect(app, outside, local);
            Check(!stale.HasConfiguration && stale.InstanceChoices.Count == 1 &&
                stale.InstanceChoices[0] == global,
                "stale instance selection silently fell back to a different global instance");
            Console.WriteLine("PASS MO2 portable/global coexistence, relocated common data base, exact profile isolation and portable lock");
        }
        finally { if (Directory.Exists(home)) Directory.Delete(home, recursive: true); }
    }

    public static void Run()
    {
        RunMixedLayouts();
        string home = Path.Combine(Path.GetTempPath(), "gco-mo2-selection-" + Guid.NewGuid().ToString("N"));
        try
        {
            string mo2 = Path.Combine(home, "MO2");
            string game = Path.Combine(home, "Cyberpunk 2077");
            string baseDir = Path.Combine(home, "separate-instance-data");
            string mods = Path.Combine(baseDir, "mods");
            string profiles = Path.Combine(baseDir, "profiles");
            static void Put(string path, string value)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, value);
            }

            Put(Path.Combine(mo2, "ModOrganizer.ini"),
                "[Settings]\nbase_directory=" + baseDir + "\n" +
                "mod_directory=" + mods + "\n" +
                "profiles_directory=" + profiles + "\n" +
                "overwrite_directory=" + Path.Combine(baseDir, "overwrite") + "\n" +
                "selected_profile=Heavy\n");
            Put(Path.Combine(game, "bin", "x64", "Cyberpunk2077.exe"), "exe");
            Put(Path.Combine(game, "bin", "x64", "plugins", "cyber_engine_tweaks",
                "mods", "Physical", "init.lua"), "physical");
            Put(Path.Combine(mods, "Alpha", "bin", "x64", "plugins", "cyber_engine_tweaks",
                "mods", "Alpha", "init.lua"), "alpha");
            Put(Path.Combine(mods, "Beta", "r6", "scripts", "Beta", "mod.reds"), "beta");
            Put(Path.Combine(mods, "Beta", "r6", "scripts", "Beta", "nested", "second.reds"), "second");
            Put(Path.Combine(mods, "Beta", "r6", "scripts", "AnotherFolder", "third.reds"), "third");
            Put(Path.Combine(mods, "Alpha", "red4ext", "RED4ext.dll"), "not a verified PE");
            Put(Path.Combine(mods, "Alpha", "engine", "tools", "scc.exe"), "not an official compiler");
            Put(Path.Combine(mods, "Alpha", "engine", "tools", "scc_lib.dll"), "unverified library");
            Put(Path.Combine(mods, "Alpha", "engine", "config", "base", "scripts.ini"), "config");
            Put(Path.Combine(mods, "Alpha", "bin", "x64", "plugins", "cyber_engine_tweaks",
                "mods", "0-Engine", "init.lua"), "engine");
            Put(Path.Combine(profiles, "Heavy", "modlist.txt"), "+Alpha\n+Beta\n");
            Put(Path.Combine(profiles, "Minimal", "modlist.txt"), "+Beta\n-Alpha\n");

            var heavy = Mo2ProfileSelectionService.Inspect(mo2, null, "Heavy", game);
            if (!heavy.Recognized || heavy.CandidateSource is null ||
                heavy.CandidateSource.CetOwners != 3 ||
                heavy.CandidateSource.RedscriptFiles != 3 ||
                heavy.CandidateSource.CetModCount != 2 ||
                heavy.CandidateSource.RedscriptModCount != 1 ||
                heavy.AvailableProfiles.Count != 2 ||
                heavy.AllowsProfilerInstallation || heavy.AllowsGeneration)
                throw new InvalidDataException("MO2_HEAVY_PROFILE_SELECTION_OR_READONLY_GUARD_FAILED");

            var minimal = Mo2ProfileSelectionService.Inspect(mo2, null, "Minimal", game);
            if (!minimal.Recognized || minimal.CandidateSource?.CetOwners != 1 ||
                minimal.CandidateSource.RedscriptFiles != 3 ||
                minimal.CandidateSource.CetModCount != 1 ||
                minimal.CandidateSource.RedscriptModCount != 1)
                throw new InvalidDataException("MO2_SELECTED_PROFILE_NOT_ISOLATED");

            var heavyFramework = FrameworkPreflight.InspectMo2(game, heavy.CandidateSource!);
            var minimalFramework = FrameworkPreflight.InspectMo2(game, minimal.CandidateSource!);
            FrameworkGateStatus Gate(FrameworkPreflightResult result, string name) =>
                result.Gates.Single(g => g.Name == name);
            if (!Gate(heavyFramework, "0-Engine").Ready ||
                !Gate(heavyFramework, "RED4ext").Present || Gate(heavyFramework, "RED4ext").Ready ||
                !Gate(heavyFramework, "redscript").Present || Gate(heavyFramework, "redscript").Ready ||
                Gate(minimalFramework, "0-Engine").Present ||
                Gate(minimalFramework, "RED4ext").Present ||
                Gate(minimalFramework, "redscript").Present)
                throw new InvalidDataException("MO2_FRAMEWORK_GATES_IGNORED_EFFECTIVE_PROFILE_OR_ACCEPTED_UNVERIFIED_BYTES");

            var invalid = Mo2ProfileSelectionService.Inspect(mo2, null, "OtherInstanceProfile", game);
            if (invalid.Recognized || invalid.CandidateSource != null)
                throw new InvalidDataException("MO2_UNKNOWN_PROFILE_ACCEPTED");

            var wrongGame = Mo2ProfileSelectionService.Inspect(mo2, null, "Heavy", home);
            if (wrongGame.Recognized)
                throw new InvalidDataException("MO2_UNVERIFIED_GAME_ACCEPTED");

            File.Delete(Path.Combine(profiles, "Heavy", "modlist.txt"));
            var absent = Mo2ProfileSelectionService.Inspect(mo2, null, "Heavy", game);
            if (absent.Recognized || absent.CandidateSource?.GameOnlyFallback != true)
                throw new InvalidDataException("MO2_MISSING_MODLIST_TREATED_AS_VERIFIED_PROFILE");
        }
        finally
        {
            if (Directory.Exists(home)) Directory.Delete(home, recursive: true);
        }
        Console.WriteLine("PASS MO2 selected-profile source admission and read-only safety");
    }
}
