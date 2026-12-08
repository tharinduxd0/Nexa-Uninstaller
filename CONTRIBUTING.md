# Contributing

Thanks for your interest in improving Nexa Uninstaller. Bug reports, feature ideas, documentation fixes, testing, and pull requests are welcome.

## Before you start

- For a large change, open an issue first to discuss the scope and safety implications.
- Check the README feature matrix so proposals do not duplicate work or misstate what is implemented.
- Keep pull requests focused and describe the behavior change and how you tested it.

## Build and test

Use Windows with the .NET 8 SDK:

```powershell
dotnet build .\NexaUninstaller.csproj -c Release
dotnet run --project .\tests\NexaUninstaller.SmokeTests\NexaUninstaller.SmokeTests.csproj -c Release
```

Add or update focused smoke tests when behavior changes. Cleanup changes should preserve the app's review and backup safeguards.

## Privacy and safety

- Never include credentials, access tokens, private user data, or unredacted diagnostic reports.
- The in-app report flow opens a public GitHub issue form; review all details before submitting.
- Do not broaden file or registry cleanup behavior without clear evidence, explicit review, and tests for safety boundaries.
