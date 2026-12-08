using System.Runtime.InteropServices;

namespace NexaUninstaller.Services;

public static class BugReportService
{
    private const string NewIssueUrl = "https://github.com/tharinduxd0/Nexa-Uninstaller/issues/new";

    public static string GetSystemDetails()
    {
        var version = typeof(App).Assembly.GetName().Version;
        var appVersion = version is null ? "unknown" : version.ToString(3);

        return string.Join(Environment.NewLine,
        [
            $"- Nexa version: {appVersion}",
            $"- Windows: {RuntimeInformation.OSDescription}",
            $"- OS architecture: {RuntimeInformation.OSArchitecture}",
            $"- Process architecture: {RuntimeInformation.ProcessArchitecture}",
            $"- .NET runtime: {RuntimeInformation.FrameworkDescription}"
        ]);
    }

    public static Uri CreateIssueUri(bool includeSystemDetails)
    {
        var body = """
                   ## Problem description
                   <!-- Describe what happened. -->

                   ## Steps to reproduce
                   <!-- List the steps that reproduce the problem. -->

                   ## Expected behavior
                   <!-- Describe what you expected to happen. -->

                   ## Actual behavior
                   <!-- Describe what actually happened. -->
                   """;

        if (includeSystemDetails)
        {
            body += $"\n\n## Basic system details\n{GetSystemDetails()}";
        }

        var title = Uri.EscapeDataString("Bug report: Nexa Uninstaller");
        var encodedBody = Uri.EscapeDataString(body);
        return new Uri($"{NewIssueUrl}?title={title}&body={encodedBody}", UriKind.Absolute);
    }
}
