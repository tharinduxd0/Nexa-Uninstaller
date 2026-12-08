# Nexa Uninstaller

**Version 0.3.0 — preview release**

Nexa Uninstaller is an open-source Windows software manager and uninstaller built with .NET 8 and WPF. It helps you discover registered desktop apps, run their uninstallers, review supported leftover candidates, and manage registry backups.

Nexa is an early preview, and several planned capabilities are not implemented yet; the status tables below describe exactly what works today.

**Want to build it with me?** Contributions, bug reports, ideas, testing, and pull requests are welcome. Start with a [GitHub issue](https://github.com/tharinduxd0/Nexa-Uninstaller/issues) and see [CONTRIBUTING.md](CONTRIBUTING.md) to get started.

## Functional requirements review

| Requirement area | Status | Implemented behavior and remaining gaps |
|---|---|---|
| Application discovery (FR-APP) | Complete | Reads per-user and machine uninstall registrations in 32-bit and 64-bit registry views; shows name, publisher, version, date, estimated size, install location, and uninstall command; displays the registered application icon when available and initials otherwise; filters system components; searches, refreshes, sorts by column, opens install folders, exports CSV, and opens the selected uninstall registration in Registry Editor. |
| Main UI (FR-UI) | Complete | Includes goal-grouped navigation, program details, search, sort, multi-select, context actions, double-click uninstall, Ctrl+F/F5/Delete shortcuts, cleanup and appearance settings, a structured privacy-disclosed GitHub bug report form, confirmations, and error dialogs. Users can switch between light and dark themes, choose from six accent colors, print the current installed-program or history view, and import/export validated JSON settings. An operation progress bar and status text report inventory refresh, uninstall batches, scans, and per-item cleanup progress. |
| Standard uninstall (FR-UN) | Partial | Runs the registered interactive uninstall command after confirmation, waits for its process, reports common cancel/reboot exit codes, prevents a second click while it runs, and records results. It cannot reliably identify every vendor's cancellation/partial-failure semantics, uninstall across accounts, or detect all reboot requirements. |
| Quick and batch uninstall | Partial | Quick mode uses only a registered `QuietUninstallString` after a warning and confirmation. Batch mode runs selected registered uninstallers sequentially, continues after individual launch failures, and summarizes outcomes. Batch leftover review remains a per-application action. |
| Leftover scanning and cleanup (FR-SCAN) | Partial | By default, exact-name folders in common application-data locations and direct exact-name `Software` registry keys are shown for review after a successful uninstaller exit and disappearance from the inventory. Items start unchecked; selected folders go to the Recycle Bin and selected registry keys are backed up before removal. An explicit opt-in can automatically process these same limited candidates. Safe/Moderate/Advanced modes, broad file-level scanning, cross-account scanning, and ownership/dependency analysis are not implemented. |
| Registry management (FR-REG) | Partial | Scans exact-name keys in supported 32/64-bit views; exports selected keys to `.reg`, hashes the export, deletes only after confirmation, and supports restore with integrity validation. It does not scan arbitrary values or guarantee that exact-name keys are exclusively owned by the application. |
| Filesystem management (FR-FS) | Partial | Considers direct child folders of common user/system application-data locations; removal uses the Windows Recycle Bin. Individual file selection, long-path validation, locked-file scheduling, and shared-file dependency analysis are not implemented. |
| Forced uninstall (FR-FORCE) | Partial | "Force cleanup" reviews exact-name application-data folders, a narrowly validated registered install folder, and the matching uninstall registration. Items are unchecked and require confirmation; this does not stop running components, scan arbitrary paths, or guarantee a complete uninstall. |
| Installation monitoring and trace logs (FR-MON) | Not implemented | No installation event capture or trace-log import/export. |
| Remote Logs Database (FR-LOG) | Not implemented | No service endpoint, API contract, or server is supplied. Nexa makes no background network requests; the separate report action only opens the user-initiated GitHub issue form. |
| Windows Apps (FR-WINAPP) | Not implemented | No packaged-app enumeration, reset, termination, or removal. |
| Browser extensions (FR-BR) | Not implemented | No browser profile or extension integration. |
| Hunter Mode (FR-HUN) | Not implemented | No desktop target/window identification. |
| Autorun Manager (FR-AUTO) | Not implemented | No startup, service, or scheduled-task changes. |
| Junk/history/evidence cleaners and permanent deletion (FR-JUNK/HC/EV/DEL) | Not implemented | These destructive tools are not present. |
| Windows Tools (FR-WT) | Not implemented | No utility launcher module. |
| Backup Manager (FR-BACK) | Partial | Lists and restores integrity-checked registry exports created by Nexa. Folder recovery relies on Windows Recycle Bin. System restore points and full file backup/restore are not implemented. |
| History/reporting (FR-HIST) | Partial | Keeps up to 100 local uninstall and cleanup result records. It does not capture detailed per-item scan metadata or every module's history. |
| Licensing, updates, configuration, portable edition | Partial | A local setting stores the opt-in automatic-cleanup preference. No licensing backend, update service, general settings import/export, or portable activation model is supplied. |

## Product feature implementation checklist

The following checklist records the requested product scope and its current Nexa implementation status. It is a roadmap/status table, not a claim that every feature is already available.

| # | Capability | Nexa status |
|---:|---|---|
| 1 | Forced uninstall | Partial — limited, reviewed forced cleanup; it does not stop processes or guarantee full removal |
| 2 | Quick uninstall | Partial — uses the registered quiet command after confirmation |
| 3 | Multiple / batch uninstall | Partial — sequential registered uninstallers; leftover review is per application |
| 4 | Extended leftover scanning | Partial — limited exact-name candidates only |
| 5 | Safe, Moderate, and Advanced scan modes | Not implemented |
| 6 | Windows Apps uninstaller | Not implemented |
| 7 | Browser extensions uninstaller | Not implemented |
| 8 | Leftover removal | Partial — candidates require review; cleanup follows a successful uninstall |
| 9 | Scan leftovers across Windows accounts | Not implemented |
| 10 | Standard-user uninstall support | Partial — current-user registrations are supported; cross-account operations are not |
| 11 | Automatic leftover deletion | Partial — optional, off by default; after a confirmed successful uninstall it processes only supported exact-name candidates, recycles folders, and backs up registry keys |
| 12 | Uninstall summary | Partial — results are recorded, with limited outcome detail |
| 13 | Real-time installation monitoring | Not implemented |
| 14 | Installation change logs | Not implemented |
| 15 | Traced programs | Not implemented |
| 16 | Remote Logs Database | Not implemented — no service endpoint or API contract is configured |
| 17 | Log-based uninstall | Not implemented |
| 18 | Log-based leftover removal | Not implemented |
| 19 | Backup Manager | Partial — manages Nexa registry exports; folder recovery uses the Windows Recycle Bin |
| 20 | Full Windows Registry backup | Partial — selected cleanup keys are exported, not the full registry |
| 21 | Automatic/periodic registry backups | Not implemented |
| 22 | System Restore point creation | Not implemented |
| 23 | Multi-level uninstall backup | Not implemented |
| 24 | Autorun Manager | Not implemented |
| 25 | Junk Files Cleaner | Not implemented |
| 26 | History Cleaner | Not implemented |
| 27 | Browser history/cookie/cache cleaner | Not implemented |
| 28 | Windows Cleaner | Not implemented |
| 29 | MS Office Cleaner | Not implemented |
| 30 | Evidence Remover / free-space wiping | Not implemented |
| 31 | Unrecoverable file deletion | Not implemented |
| 32 | Windows Tools launcher | Not implemented |
| 33 | Batch uninstall of Windows Apps | Not implemented |
| 34 | Batch uninstall of browser extensions | Not implemented |
| 35 | Reset supported Windows Apps | Not implemented |
| 36 | Terminate Windows Apps | Not implemented |
| 37 | Command-line uninstall operations | Not implemented |
| 38 | Custom tools in Windows Tools | Not implemented |
| 39 | Dark mode | Complete — light/dark themes can be selected and persist across launches |
| 40 | UI color customization | Complete — six accent colors can be selected and persist across launches |
| 41 | Settings export/import | Complete — validated JSON imports/exports include appearance and cleanup preferences; imported automatic cleanup is explicitly confirmed |
| 42 | Uninstall history | Partial — local history stores up to 100 records |
| 43 | Silent automatic updates | Not implemented |
| 44 | Long-path support | Not implemented or verified |
| 45 | Portable edition | Not implemented |
| 46 | Professional technical support | Not implemented |
| 47 | Multi-computer licensing | Not implemented |
| 48 | 30-day trial | Not implemented |

The earlier requirements matrix remains the implementation conformance statement; capabilities marked partial or not implemented above should not be treated as complete.

## Non-functional requirements review

| Area | Status |
|---|---|
| Platform and compatibility | Windows 10+; x64 .NET 8 WPF. Reads common 32-bit/64-bit and per-user/machine uninstall registrations. Other installation technologies and cross-account operations remain unsupported. |
| Privacy and availability | Inventory, history, settings, and backups are local. After confirmation, the user-initiated bug-report flow opens GitHub with optional app/system details and a structured form; it never submits automatically and does not include usernames, device names, installed-app lists, or file paths. Core discovery does not require Internet access. |
| Least privilege and authorization | Nexa does not force elevation. Uninstall and cleanup actions require confirmation; registry writes that need administrator rights fail with an error instead of being silently elevated. |
| Cleanup safeguards | Ordinary leftover candidates are restricted to exact-name direct children of known application-data roots. Forced cleanup may additionally offer the selected app's registered install directory only when it is a direct child of an allowed root and its name exactly matches the app; uninstall-registration removal is bound to the selected registry hive/view/key. Folders are checked for reparse points and registry keys are backed up. Review is the default; automatic cleanup is a separate explicit opt-in and uses the same restricted candidates. These heuristics cannot prove ownership. |
| Recovery and data integrity | Registry exports have SHA-256 integrity checks and a local manifest. Restore is confirmed. Backups are not encrypted or protected from another process running as the same user; there is no transaction-wide rollback. |
| Performance and responsiveness | Leftover scanning and cleanup run off the UI thread. Discovery still runs synchronously. Startup/discovery/scan targets have not been benchmarked; cancellation, bounded concurrency, memory/CPU measurements, and large-inventory tests are outstanding. |
| Reliability and diagnostics | Individual scan/delete errors are reported. The app has no general diagnostic log, crash recovery system, or complete error-code catalog. |
| Accessibility and usability | Uses standard WPF controls, readable labels, review-before-delete, and explicit confirmation. Keyboard/screen-reader behavior has not had a dedicated audit. |
| Maintainability and tests | Discovery, cleanup, backup, uninstall, history, and settings are separate services. A no-third-party-package smoke-test project checks discovery ordering, quiet-command selection, settings persistence, validated settings import/export and legacy defaults, forced-cleanup candidate guards, folder safety boundaries, and registry backup/delete/restore round-trips. Broader automated acceptance and compatibility tests are not included. |
| Security and remote services | Commands are launched without a command shell; registry utilities receive separated arguments. The app stores no GitHub credentials and does not submit issues automatically; report details are sent to GitHub only after the user chooses to open the form, and the issue is public if submitted. No downloaded data, licensing, or update payloads are handled. Code signing and executable-publisher validation are not implemented. |

The functional matrix and capability checklist describe the current conformance status. Partial or unimplemented capabilities should not be treated as passing requirements.

## UI design

The current UI uses goal-grouped navigation, a searchable/sortable multi-select application table, a persistent selected-program details panel, standard/quick/batch uninstall actions, limited forced cleanup, opt-in automatic cleanup, an advanced-tools availability page, a privacy-disclosed structured GitHub bug report form, appearance and settings transfer, printable inventory/history views, operation progress reporting, contextual actions, keyboard shortcuts, and separate review/recovery dialogs. It uses native WPF controls and Windows rendering; OpenGL is intentionally not used because this application is a data-heavy desktop utility, not a 3D or custom-canvas application.

## Contributing

Contributions are welcome. Please open an issue before making a large change so we can agree on the scope and safety implications first. For pull requests:

- Keep changes focused and explain user-visible behavior.
- Build on Windows with the .NET 8 SDK and run the smoke tests.
- Add or update tests for behavior changes and keep the feature-status documentation accurate.
- Do not include credentials, private user data, or unredacted diagnostic reports.

## Build, run, and test

Install the .NET 8 SDK on Windows.

- Double-click `Run-NexaUninstaller.bat` to build the current source and open the application.
- Double-click `Test-NexaUninstaller.bat` to run the isolated smoke tests.
- Or run:

```powershell
dotnet build .\NexaUninstaller.csproj -c Release
dotnet run --project .\NexaUninstaller.csproj -c Release
dotnet run --project .\tests\NexaUninstaller.SmokeTests\NexaUninstaller.SmokeTests.csproj -c Release
```

The registry round-trip smoke test creates and removes a uniquely named test key under the current user's `Software` registry branch and stores temporary backups under a unique temporary directory.

## Publish

```powershell
dotnet publish .\NexaUninstaller.csproj -c Release -r win-x64 --self-contained false -p:PublishDir=.\NexaBuild\publish\
```

The published build requires the .NET 8 Desktop Runtime on the target computer.
