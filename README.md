# co-creative apps

Small apps for everyday work, built with Blazor WebAssembly and the [co-creative .NET libraries](https://co-creative.github.io/).
They run completely in the browser: no server, no account, and the user's data stays on their device.

| App | What | Libraries |
|---|---|---|
| [`payqr`](apps/payqr) | Turns an invoice (PDF, UBL or photo) into a payment QR code, and remembers what was paid | netepc, netid, netdata |
| [`validator`](apps/validator) | Finds typing errors in numbers: IBAN, structured reference, VAT number, payment card, EAN and more | netid |
| `finance` | Planned: explore your transactions | netdata, netcsv |
| `csv-workbench` | Planned: clean and query CSV files | netcsv, netdata |

## Build and run

You need the .NET 11 SDK, PowerShell 7 and Node.js (only to fetch the text recognition). Once:

```powershell
dotnet workload install wasm-tools
./tools/Restore-Ocr.ps1
$env:NUGET_AUTH_TOKEN = gh auth token   # CoCreative.UI is on GitHub Packages; needs the read:packages scope
```

Then:

```powershell
dotnet run --project apps/payqr/PayQr            # one app
dotnet test --solution CoCreative.Apps.slnx      # all tests
./tools/Build-Site.ps1                           # the complete site, in _site
```

## How it is organised

```
landing/    the page with a tile for each app
apps/       one folder per app: app.json and icon.svg (its tile), the project and its tests
shared/     Storage    the SQLite database, kept in the browser; backup and restore
            Documents  reads invoices: UBL, the text of a PDF, or OCR with Tesseract.js
            Shell      the frame around every app, and the offline support
tools/      builds the site, fetches the OCR files, checks the invoice reader on a folder of real invoices
```

An app must stay easy to move to a repository of its own:

1. An app never references another app, only `shared/` and NuGet packages.
2. An app builds, runs and installs on its own, and has its own database and backup.
3. Code goes to `shared/` when a second app needs it, not before.

**A new app** is a folder in `apps/` with an `app.json` and an `icon.svg`. Without a `project` in `app.json`, its tile says
that it is planned. Add its projects to `CoCreative.Apps.slnx`.

## Decisions

- **Storage.** SQLite works on a file in memory. After every change the complete file goes to the browser's origin private
  file system. A second tab with the same app is refused, because two copies would overwrite each other.
- **One page per app.** GitHub Pages has no fallback for the addresses inside an app. Keep the state in the page or in the
  query string. It still needs a `Router`: QuickGrid sorts and pages by links, which reload the app without one.
- **Own domain.** Host the site on a domain of its own, not on `co-creative.github.io`: everything on one origin can read the
  same storage, and the playgrounds there run code from shared links.
- **Nothing leaves the device.** The content security policy in each `index.html` only allows connections to the site itself.

## Licence

MIT, see [LICENSE](LICENSE). The OCR files are Apache 2.0; their licences are published next to them.
