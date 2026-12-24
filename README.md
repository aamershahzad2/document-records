# Document Records

A Windows desktop app for recording personal documents (passports, Pakistani CNIC/NICOP,
German Personalausweis and residence permits, visas, driving licences, certificates) and
watching their expiry dates.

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

## Installer
`installer/build-installer.sh [version]` publishes the app and builds `DocumentRecords-Setup-<version>.exe`
with NSIS. The setup installs per user (no admin rights) to `%LOCALAPPDATA%\Programs\DocumentRecords`,
adds Start menu and optional desktop / start-with-Windows shortcuts, and registers an uninstaller in
Settings > Apps. Uninstalling asks before deleting your saved documents and scans.
