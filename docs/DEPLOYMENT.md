# Deployment

## Requirements and local production build

- .NET 10 SDK for local builds.
- Node.js 22+ and npm for the Tailwind and JavaScript asset builds.
- Docker deployment uses the multi-stage `Dockerfile` and builds from the solution directory (`WebScraper/`).

Run the production build and automated checks from the solution directory:

```powershell
dotnet clean .\NovelReader.sln
dotnet build .\NovelReader.sln -c Release
dotnet test .\NovelReader.sln
Set-Location .\src\NovelReader.Client
npm run test:import
```

The client MSBuild targets install npm dependencies when needed, build Tailwind CSS, and bundle the IndexedDB and local-import modules. To run the Tailwind build explicitly:

```powershell
Set-Location .\src\NovelReader.Client
npm run css:build
```

## Docker

Run these commands from `WebScraper/`, where the Dockerfile and solution are located:

```powershell
docker build -t novel-reader .
docker run --rm -p 8080:8080 novel-reader
```

The container listens on HTTP port 8080. Open `http://localhost:8080` for local evaluation. The `/health` endpoint returns an OK response when the server is running.

For a public deployment, serve the app over HTTPS: the service worker, offline experience, and PWA installation require a secure context. Use a properly managed TLS certificate and do not commit certificate passwords or other secrets. The current app does not configure forwarded-header trust for TLS-terminating reverse proxies; configure that trust explicitly before deploying behind such a proxy, or terminate TLS in the application host.

## Scraping configuration

Server defaults are in `src/NovelReader.Server/appsettings.json`. Review these before deploying:

- `Scraping:AllowedHosts` must list only the source hosts the deployment intends to permit. Defaults include Gutenberg, English Wikisource, and English Wikipedia.
- `Scraping:UserAgent` should identify the application and provide a contact path if the deployment has one.
- `Scraping:PerHostDelayMs`, `Scraping:JitterMs`, `Scraping:MaxConcurrencyPerHost`, and `Scraping:RobotsTimeoutMs` control request pacing and robots checks.

ASP.NET Core environment variables can override configuration with double underscores (for example, `Scraping__PerHostDelayMs`). Do not use wildcard host allowlists. DNS/private-address safety checks, robots.txt enforcement, request throttling, and chapter sanitization remain enabled by the application.

Wikisource and Wikipedia fetch article HTML only under `/wiki/<Title>`. Do not add API endpoints or bypass robots.txt; a robots denial is returned as a clear error.

### Optional generic article source

`GenericArticleSource:Sites` is empty in the supplied production configuration. The source is inactive unless a complete site entry is configured. Each entry requires an exact `host`, `titleSelector`, `chapterListSelector`, `contentSelector`, and a `permissionNote` that records the owner's permission for automated personal use. The site's host must also appear in `Scraping:AllowedHosts`.

Adding a site requires the client's written permission from the site owner before deployment. Keep a record of the permission and its scope; do not treat a public site or a permissive robots.txt as permission. Example shape only (not preconfigured):

```json
{
  "GenericArticleSource": {
    "Sites": [
      {
        "Host": "your-authorized-host.example",
        "TitleSelector": "h1",
        "ChapterListSelector": ".chapter-list",
        "ContentSelector": "main",
        "PermissionNote": "Written permission for automated personal use granted YYYY-MM-DD; internal record reference."
      }
    ]
  }
}
```

Add the same exact host to `Scraping:AllowedHosts`. The configured selectors are CSS selectors; chapter-list links are restricted to the configured host, then fetched through the standard URL safety, DNS, robots.txt, and rate-limiting pipeline. The generic source has no real site preconfigured and is not an image scraper.

The `demo` source and `demo.local` host are available only in the Development environment. Do not enable the development environment in production.

## Browser storage and operations

Novel and chapter data live in each user's browser IndexedDB, not on the server. Server redeployment does not migrate browser data, and there is no server-side backup or account sync. Browser quota and persistent-storage decisions are controlled by the browser and device.

The service worker caches the app shell and loaded same-origin resources, while the API and remote source requests remain network operations. Local EPUB/TXT/CBZ/ZIP imports are parsed in the browser and saved in IndexedDB. Browser storage usage includes image page Blobs and remains subject to each user's quota and persistence decision. Test offline behavior against the actual production origin after a successful online visit; localhost development behavior is not a substitute for validating the deployed HTTPS origin.

## Supporting documentation

- User workflows and limitations: [USER_GUIDE.md](./USER_GUIDE.md)
- Browser-only verification checklist: [MANUAL_QA.md](./MANUAL_QA.md)
