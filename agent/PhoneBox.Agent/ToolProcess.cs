using System.Diagnostics;

namespace PhoneBox.Agent;

/// <summary>Bounded execution for optional tools. Cancellation also reaps the process tree.</summary>
internal static class ToolProcess
{
    public static string? Find(string tool) => Find(tool, Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsWindows(), CanStart);

    internal static string? Find(string tool, string? pathEnv, bool isWindows, Func<string, bool> canStart)
    {
        var names = isWindows
            ? (tool.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? new[] { tool } : new[] { tool + ".exe", tool })
            : [tool];
        var dirs = (pathEnv ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Concat(isWindows ? [] : new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" });
        // A file that cannot be started (no execute bit) is skipped, as when the system walks PATH, and a relative PATH entry
        // gives an absolute path, so the result does not depend on the working directory when it is started later.
        var found = dirs.SelectMany(d => names.Select(n => Path.Combine(d.Trim('"', ' '), n))).FirstOrDefault(canStart);
        return found is null ? null : Path.GetFullPath(found);
    }

    private static bool CanStart(string path)
    {
        if (!File.Exists(path)) return false;
        if (OperatingSystem.IsWindows()) return true;
        try { return (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    internal sealed record Result(int ExitCode, string Output, string Error);

    /// <summary>
    /// No adb is started while Windows ends the session: a process started then cannot initialize and Windows shows
    /// "adb.exe - Application Error (0xc0000142)" (#179, #1658). Every adb the agent starts goes through here or through
    /// <see cref="AdbReverse.Adb(string, IEnumerable{string}, CancellationToken, bool)"/>, so one check covers them all (the
    /// updater, Wi-Fi ADB, the phone mic's push, the server restart); callers already handle an IOException from a tool.
    /// </summary>
    internal static void RefuseAdbWhileSessionEnds(string? file)
    {
        if (file is not null && Path.GetFileNameWithoutExtension(file).Equals("adb", StringComparison.OrdinalIgnoreCase) && AdbReverse.SessionEnding)
            throw new IOException("the session is ending: adb is not started");
    }

    public static Task<Result> RunAsync(ProcessStartInfo start, TimeSpan timeout, CancellationToken ct) => RunAsync(start, timeout, ct, null);

    /// <param name="stdin">Text written to the program's standard input before it is closed; null leaves the input alone.</param>
    public static async Task<Result> RunAsync(ProcessStartInfo start, TimeSpan timeout, CancellationToken ct, string? stdin)
    {
        ct.ThrowIfCancellationRequested();
        // A Finder-launched macOS app (and a Linux user service) gets a short PATH without Homebrew's folders, so a bare tool
        // name such as "gh" would not start although it works in a terminal (#1770). Find() also looks in the usual folders.
        if (!OperatingSystem.IsWindows() && start.FileName.Length > 0 && !start.FileName.Contains('/') && Find(start.FileName) is { } found)
            start.FileName = found;
        RefuseAdbWhileSessionEnds(start.FileName);
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = start.RedirectStandardError = true;
        start.RedirectStandardInput = stdin is not null;
        start.WorkingDirectory = AppPaths.NeutralCwd;
        using var process = Process.Start(start) ?? throw new IOException("Could not start " + start.FileName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var error = process.StandardError.ReadToEndAsync(deadline.Token);
        try
        {
            if (stdin is not null)
            {
                // inside the deadline: a program that never reads its input must not hold the caller for ever
                try { await process.StandardInput.WriteAsync(stdin.AsMemory(), deadline.Token); await process.StandardInput.FlushAsync(deadline.Token); process.StandardInput.Close(); }
                catch (IOException) { } // the program ended before it read everything: its exit code says why
            }
            await process.WaitForExitAsync(deadline.Token);
            await Task.WhenAll(output, error).WaitAsync(deadline.Token);
            return new Result(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            // bounded too: a child that outlived the kill could keep the pipes open
            try { await Task.WhenAll(output, error).WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { }
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException(Path.GetFileName(start.FileName) + " timed out");
        }
        finally
        {
            // Process.Dispose leaves the redirected streams it handed out open until they are collected: a tool polled
            // every second (pactl, playerctl) would hold two pipes per call until the next GC
            Close(process.StandardOutput);
            Close(process.StandardError);
            if (start.RedirectStandardInput) Close(process.StandardInput);
        }
    }

    private static void Close(IDisposable stream)
    {
        try { stream.Dispose(); } catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }
}
