using System.Diagnostics;
namespace Sidekick.Common.Ui.App;

/// <summary>
/// Updates a Sidekick that was built with scripts/update-from-source.ps1, which the regular updater can't update.
/// </summary>
public static class SourceUpdater
{
    /// <summary>
    /// Starts the update script in its own window. The script closes this process once the new version is built.
    /// </summary>
    /// <returns>False if this Sidekick was not built by the script.</returns>
    public static bool TryStart()
    {
        if (!OperatingSystem.IsWindows()) return false;

        var marker = Path.Combine(AppContext.BaseDirectory, "source-repository.txt");
        if (!File.Exists(marker)) return false;

        var repository = File.ReadAllText(marker).Trim();
        var script = Path.Combine(repository, "scripts", "update-from-source.ps1");
        if (!File.Exists(script)) return false;

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = true,
            WorkingDirectory = repository,
        };
        foreach (var argument in (string[])["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-ProcessId", Environment.ProcessId.ToString(), "-Pause"])
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);
        return process != null;
    }
}
