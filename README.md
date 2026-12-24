# Document Records

A Windows desktop app for recording personal documents (passports, Pakistani CNIC/NICOP,
German Personalausweis and residence permits, visas, driving licences, certificates) and
watching their expiry dates.

**[Download the setup for Windows](https://github.com/aamershahzad2/document-records/releases/latest/download/DocumentRecords-Setup.exe)**
(about 50 MB, free, for 64-bit Windows 10 version 1809 or newer and Windows 11)

![Dashboard with document counts, an expiry timeline and the next documents to renew](docs/screenshots/dashboard.png)

## Install
1. Download `DocumentRecords-Setup.exe` with the link above and open it.
2. The setup isn't code-signed yet, so Windows may show "Windows protected your PC".
   Click **More info**, then **Run anyway**. To check your download first, compare
   `Get-FileHash DocumentRecords-Setup.exe` in PowerShell with `SHA256SUMS.txt` on the
   [release page](https://github.com/aamershahzad2/document-records/releases/latest).
3. Follow the steps. You don't need administrator rights or anything else installed.

To update, run the newer setup over the old one. Your documents are kept.
To remove the app, go to Settings > Apps. It asks before deleting your saved documents.

## Screenshots
All people and documents shown are made up.

| | |
|---|---|
| ![List of documents with status and time left](docs/screenshots/documents.png) Documents | ![One document with its countdown, scan and details](docs/screenshots/details.png) Document details |
| ![Form for editing a document](docs/screenshots/edit.png) Add or edit | ![Startup reminder listing documents that need attention](docs/screenshots/reminder.png) Startup reminder |
| ![Settings page](docs/screenshots/settings.png) Settings | ![Dashboard in the dark theme](docs/screenshots/dashboard-dark.png) Dark theme |

## Features
- Add, edit and delete documents: type, country, holder, number, issuing authority,
  issue and expiry dates, notes, and an optional scan or photo (PDF or image).
- Status for every document: **Expired** (red), **Expiring soon** (amber), **Valid** (green), **No expiry**.
- "Warn days before" per document. Defaults: passport 180, residence permit 120, visa 60, others 90.
- Banner and counters at the top, and a reminder dialog at startup listing what needs attention.
- Search by name, number or country, and filter by status. List sorted by soonest expiry.
- WhatsApp alerts (Settings > WhatsApp alerts): sends a WhatsApp message through the WhatsApp Business
  Cloud API when a document enters its warning window, at 30 and 7 days left (optional) and when it expires.
  Each alert is sent once per document and expiry date. Needs a Meta app with WhatsApp, the sender's phone
  number ID, an access token (stored encrypted with Windows DPAPI) and an approved Utility template with five
  body variables: {{1}} type, {{2}} number, {{3}} holder, {{4}} expiry date, {{5}} time left.
- Shortcuts: Ctrl+N add, double-click edit, Del delete, F5 refresh.

## Privacy
Everything stays on your PC. There is no account, and reading text from photos happens on the PC too.
The only exception is WhatsApp alerts, which are off until you set them up: they send the document's type,
number, holder and expiry date to Meta's WhatsApp service.

## Where data is stored
`%LOCALAPPDATA%\DocumentRecords\documents.db` (SQLite) and scans in `...\DocumentRecords\scans\`.
Click **Data folder** in the app to open it, and back that folder up. Data is not encrypted,
so keep the folder on a protected Windows account.

## Build and run
Requires the .NET 10 SDK on Windows (Visual Studio 2026 or `dotnet` CLI).

```
dotnet run --project src/DocumentRecords.App
dotnet test
```

Single portable exe:
```
dotnet publish src/DocumentRecords.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

## Project layout
- `src/DocumentRecords.Core` – models, expiry rules, EF Core SQLite storage (no UI, testable).
- `src/DocumentRecords.App` – WPF UI (MVVM with CommunityToolkit.Mvvm).
- `tests/DocumentRecords.Tests` – xUnit tests for expiry rules and storage.
- `tools/Screenshots` – takes the screenshots above on a clean Windows machine, with made-up records.

## Installer and releases
`installer/build-installer.sh [version]` publishes the app and builds `DocumentRecords-Setup-<version>.exe`
with NSIS. It installs per user to `%LOCALAPPDATA%\Programs\DocumentRecords`, adds Start menu and optional
desktop shortcuts, and registers an uninstaller in Settings > Apps.

GitHub Actions builds the setup for every pull request and tests installing, opening and uninstalling it on
Windows. To release a new version, raise `<Version>` in `DocumentRecords.App.csproj` and merge to `main`.
