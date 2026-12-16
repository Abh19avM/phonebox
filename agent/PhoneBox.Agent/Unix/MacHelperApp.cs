namespace PhoneBox.Agent;

/// <summary>
/// Builds one of the small helper apps the agent makes on the Mac with Apple's Swift compiler (the notifier, the calendar
/// reader): compiled, given the PhoneBox icon, signed ad hoc, and moved into place with its version stamp last.
/// </summary>
internal static class MacHelperApp
{
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromSeconds(240);

    /// <summary>Builds <paramref name="appName"/> (its program <paramref name="exeName"/>) in <paramref name="dir"/>; true when it is in place.</summary>
    public static async Task<bool> BuildAsync(MacAppNotifier.Run run, string dir, string appName, string exeName, string source, byte[] icon,
        string infoPlist, string version, CancellationToken ct)
    {
        var stage = Path.Combine(dir, "build");
        var app = Path.Combine(dir, appName);
        // The whole app is made and signed in the build folder and moved into place last, with the version stamp after it: a build
        // cut short at any point leaves no stamp, so it is never taken for a finished one.
        File.Delete(Path.Combine(dir, "version"));
        if (Directory.Exists(stage)) Directory.Delete(stage, true);
        var staged = Path.Combine(stage, appName);
        var stagedExe = Path.Combine(staged, "Contents", "MacOS", exeName);
        Directory.CreateDirectory(Path.GetDirectoryName(stagedExe)!);
        Directory.CreateDirectory(Path.Combine(staged, "Contents", "Resources"));
        var big = Path.Combine(stage, "icon.png");
        await File.WriteAllBytesAsync(big, icon, ct);
        await File.WriteAllTextAsync(Path.Combine(stage, "main.swift"), source, ct);
        var iconset = Path.Combine(stage, "PhoneBox.iconset");
        Directory.CreateDirectory(iconset);
        foreach (var (file, pixels) in NotifierBundle.IconsetSizes)
            if ((await run("/usr/bin/sips", ["-z", pixels.ToString(), pixels.ToString(), big, "--out", Path.Combine(iconset, file)], null, TimeSpan.FromSeconds(20), ct)).Exit != 0) return false;
        if ((await run("/usr/bin/iconutil", ["-c", "icns", iconset, "-o", Path.Combine(staged, "Contents", "Resources", "PhoneBox.icns")], null, TimeSpan.FromSeconds(20), ct)).Exit != 0) return false;
        // through xcrun, which finds the compiler and the macOS SDK together (the compiler on its own cannot find the standard library);
        // the developer folder was checked first, so xcrun has nothing to offer to install
        if ((await run("/usr/bin/xcrun", ["--sdk", "macosx", "swiftc", "-O", Path.Combine(stage, "main.swift"), "-o", stagedExe], null, BuildTimeout, ct)).Exit != 0) return false;
        await File.WriteAllTextAsync(Path.Combine(staged, "Contents", "Info.plist"), infoPlist, ct);
        // an ad-hoc signature: Apple Silicon will not run an unsigned program, and macOS's permissions need an app with an identity
        if ((await run("/usr/bin/codesign", ["--force", "--deep", "-s", "-", staged], null, TimeSpan.FromSeconds(30), ct)).Exit != 0) return false;
        if (Directory.Exists(app)) Directory.Delete(app, true);
        Directory.Move(staged, app);
        await File.WriteAllTextAsync(Path.Combine(dir, "version"), version, ct);
        Directory.Delete(stage, true);
        return true;
    }

    /// <summary>Whether the app in <paramref name="dir"/> is complete and of this version.</summary>
    public static bool IsBuilt(string dir, string appName, string exeName, string version)
    {
        var stamp = Path.Combine(dir, "version");
        return File.Exists(Path.Combine(dir, appName, "Contents", "MacOS", exeName)) && File.Exists(Path.Combine(dir, appName, "Contents", "Info.plist")) &&
            File.Exists(stamp) && File.ReadAllText(stamp).Trim() == version;
    }

    /// <summary>Makes the helper's folder, readable and writable by its owner only; false when other users could write to it.</summary>
    public static bool PrepareDirectory(string dir)
    {
        // the mode overload throws on Windows, where the tests (with a fake runner) run this too; there is no helper to protect there
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(dir);
        else Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return NotifierBundle.DirectoryIsSafe(dir);
    }
}
