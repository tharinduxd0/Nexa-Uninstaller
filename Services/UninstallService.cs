using System.Diagnostics;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public enum UninstallMode
{
    Standard,
    Quick
}

public sealed class UninstallService
{
    public async Task<int?> RunAsync(InstalledApplication application, UninstallMode mode = UninstallMode.Standard)
    {
        var (executable, arguments) = SplitCommand(SelectCommand(application, mode));
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            UseShellExecute = true,
            WorkingDirectory = File.Exists(executable)
                ? Path.GetDirectoryName(executable) ?? Environment.CurrentDirectory
                : Environment.CurrentDirectory
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Windows could not start the registered uninstaller.");

        try
        {
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            // Some uninstallers delegate work to another process and close their initial process.
            return null;
        }
    }

    public static string SelectCommand(InstalledApplication application, UninstallMode mode)
    {
        var command = mode switch
        {
            UninstallMode.Standard => !string.IsNullOrWhiteSpace(application.UninstallCommand)
                ? application.UninstallCommand
                : application.QuietUninstallCommand,
            UninstallMode.Quick => application.QuietUninstallCommand,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        if (string.IsNullOrWhiteSpace(command))
        {
            var message = mode == UninstallMode.Quick
                ? "Windows did not provide a quiet uninstall command for this application."
                : "Windows did not provide an uninstall command for this application.";
            throw new InvalidOperationException(message);
        }

        return command.Trim();
    }

    private static (string Executable, string Arguments) SplitCommand(string command)
    {
        var raw = command.Trim();
        if (raw[0] == '"')
        {
            var closingQuote = raw.IndexOf('"', 1);
            if (closingQuote <= 1)
            {
                throw new InvalidOperationException("The uninstall command contains an invalid quoted executable path.");
            }

            return (raw[1..closingQuote], raw[(closingQuote + 1)..].Trim());
        }

        for (var index = raw.IndexOf(' '); index >= 0; index = raw.IndexOf(' ', index + 1))
        {
            var possibleExecutable = raw[..index].Trim('"');
            if (File.Exists(possibleExecutable))
            {
                return (possibleExecutable, raw[(index + 1)..].Trim());
            }
        }

        var separator = raw.IndexOf(' ');
        return separator < 0
            ? (raw, "")
            : (raw[..separator], raw[(separator + 1)..].Trim());
    }
}
