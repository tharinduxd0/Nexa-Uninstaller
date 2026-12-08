using System.Runtime.InteropServices;

namespace NexaUninstaller.Services;

public static class BugReportService
{
    private const string NewIssueUrl = "https://github.com/tharinduxd0/Nexa-Uninstaller/issues/new";
    private const string BugReportTemplate = "bug_report.yml";

    public static string GetSystemDetails()
    {
        return string.Join(Environment.NewLine,
        [
            $"- Nexa version: {GetAppVersion()}",
            $"- System: {GetSystemName()}",
            $"- Windows: {GetWindowsVersion()}",
            "- Installed with: Not sure",
            "- Nexa language: en",
            $"- OS architecture: {RuntimeInformation.OSArchitecture}",
            $"- Process architecture: {RuntimeInformation.ProcessArchitecture}",
            $"- .NET runtime: {RuntimeInformation.FrameworkDescription}"
        ]);
    }

    public static Uri CreateIssueUri(bool includeSystemDetails)
    {
        var parameters = new Dictionary<string, string>
        {
            ["template"] = BugReportTemplate,
            ["title"] = "Bug report: Nexa Uninstaller"
        };

        if (includeSystemDetails)
        {
            parameters["system"] = GetSystemName();
            parameters["system-version"] = GetWindowsVersion();
            parameters["nexa-version"] = GetAppVersion();
            parameters["installed-with"] = "Not sure";
            parameters["language"] = "en";
            parameters["basic-diagnostics"] = GetAdditionalDiagnostics();
        }

        var query = string.Join("&", parameters.Select(parameter =>
            $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
        return new Uri($"{NewIssueUrl}?{query}", UriKind.Absolute);
    }

    private static string GetAppVersion()
    {
        var version = typeof(App).Assembly.GetName().Version;
        return version is null ? "unknown" : version.ToString(3);
    }

    private static string GetSystemName()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return "Other";
        }

        var version = Environment.OSVersion.Version;
        if (version.Major < 10)
        {
            return "Other";
        }

        return version.Build >= 22000 ? "Windows 11" : "Windows 10";
    }

    private static string GetWindowsVersion()
        => $"{RuntimeInformation.OSDescription} (build {Environment.OSVersion.Version.Build})";

    private static string GetAdditionalDiagnostics()
    {
        return string.Join(Environment.NewLine,
        [
            $"- OS architecture: {RuntimeInformation.OSArchitecture}",
            $"- Process architecture: {RuntimeInformation.ProcessArchitecture}",
            $"- .NET runtime: {RuntimeInformation.FrameworkDescription}"
        ]);
    }
}
