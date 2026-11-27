# Web Novel Offline Reader

A Blazor Web App (.NET 10, Interactive WebAssembly) that downloads public-domain novels and stores them in the browser for offline reading.

## Requirements

- .NET 10 SDK
- Node.js 22+ (Tailwind CSS and the `idb` bundle are built locally; no CDN)

## Run locally

```bash
cd src/NovelReader.Client
npm install
cd ../../
dotnet run --project src/NovelReader.Server/NovelReader.Server.csproj
```

The client MSBuild targets run `npm install`, Tailwind, and esbuild (`idb` → `wwwroot/js/offline-db.js`) on each build.

- HTTP: http://localhost:5055
- HTTPS: https://localhost:7263

Try a public Gutenberg book such as `https://www.gutenberg.org/ebooks/84`.

## API

- `POST /api/novels/resolve` `{ "url": "https://www.gutenberg.org/ebooks/84" }`
- `POST /api/chapters/fetch` `{ "sourceName": "gutenberg", "chapter": { ... } }`

Hosts are allowlisted (`gutenberg.org` / `www.gutenberg.org`). Private and loopback addresses are rejected. Requests are serialized per host (default 1.5s + jitter) and checked against `robots.txt`.

Robots handling is fail-closed: a missing `404` or `410` is treated as "no rules"; unreachable hosts, DNS failures, timeouts, 5xx responses, redirects, and other indeterminate responses block scraping. The `robots.txt` request itself uses the same allowlist and DNS SSRF guard as source requests.

## Tests

```bash
dotnet test NovelReader.sln
```

## Docker

```bash
docker build -t novel-reader .
docker run --rm -p 8080:8080 novel-reader
```

Then open http://localhost:8080.

## Solution layout

- `src/NovelReader.Server` — host, scraping, `/api`
- `src/NovelReader.Client` — Blazor WASM UI, IndexedDB, PWA
- `src/NovelReader.Shared` — DTOs and `INovelSource`
- `tests/NovelReader.Tests` — xUnit + bUnit

## Packages added (and why)

- **AngleSharp** — parse Gutenberg HTML and sanitize chapter markup (no HTML parser in the BCL)
- **idb** — small IndexedDB wrapper, bundled with esbuild (no remote scripts)
- **esbuild** — local bundle of the IndexedDB module
- **tailwindcss / @tailwindcss/cli** — CSS build, no CDN
- **bunit** — component tests
