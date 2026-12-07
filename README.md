# Leaflight Reader

A .NET 10 Blazor Web App (Interactive WebAssembly) for collecting public-domain novels and articles, saving chapters to IndexedDB for offline reading, and syncing signed-in text libraries through Supabase. Remote sources include Gutenberg, Wikisource, and Wikipedia; EPUB, TXT, CBZ, and ZIP-of-images files can be imported locally.

## Requirements

- .NET 10 SDK
- Node.js 22+ and npm (Tailwind CSS and JavaScript bundles are built locally; no CDN)

## Run locally

From the solution directory:

```powershell
dotnet run --project .\src\NovelReader.Server\NovelReader.Server.csproj --launch-profile http
```

Open http://localhost:5055. The client MSBuild targets install npm dependencies when needed and build Tailwind CSS, self-hosted fonts, and the IndexedDB/local-import JavaScript bundles. Supabase must be configured; otherwise the app shows a full-page configuration error. Visitors can see the landing, sign-in, and create-account pages, and must sign in before opening the library or reader.

To enable cloud accounts for local development, set secrets on the Server project:

```powershell
dotnet user-secrets set "Supabase:Url" "https://your-project.supabase.co" --project .\src\NovelReader.Server\NovelReader.Server.csproj
dotnet user-secrets set "Supabase:AnonKey" "your-public-anon-key" --project .\src\NovelReader.Server\NovelReader.Server.csproj
```

Alternatively, place `Supabase__Url` and `Supabase__AnonKey` in a root `.env` file. `Supabase__Url` must be the HTTPS project API URL (`https://<project-ref>.supabase.co`), never a PostgreSQL/database connection string. In Development only, the server reads just those two allowlisted settings from `.env` when they are not already configured; user-secrets and environment/command-line settings take precedence. It ignores a non-HTTPS URL and its paired anon key. It does not load other `.env` entries. Production never reads `.env`; configure real environment variables in the host instead. No dotenv package is used.

Run [`supabase/schema.sql`](./supabase/schema.sql) in the Supabase SQL editor before signing up. Re-running it safely adds the profile fields, triggers, and backfill. Then run [`supabase/verify.sql`](./supabase/verify.sql); optional read-only account aggregates are in [`supabase/admin_queries.sql`](./supabase/admin_queries.sql). See [`docs/DEPLOYMENT.md`](./docs/DEPLOYMENT.md) for dashboard setup, local live-RLS verification, and deployment configuration.

## Features

- Resolve works from Gutenberg and Wikisource and sectioned articles from Wikipedia; the configured host allowlist and URL safety checks restrict remote requests.
- Read Wikipedia articles as sectioned chapters with CC BY-SA attribution in the detail and reader views.
- Download a chapter, indexed range, or all chapters. Requests observe robots.txt, per-host delay/jitter, and concurrency limits.
- Import EPUB/TXT files (20 MB maximum) and CBZ/ZIP image archives (50 MB compressed, 200 MB unpacked maximum) in the browser; imports are not uploaded.
- Read image chapters in single-page or vertical-scroll mode. Page Blobs are stored in IndexedDB.
- Use the two 30-chapter demo novels in Development at `https://demo.local/novels/lantern` and `https://demo.local/novels/orchard`; the demo source is not registered in production.
- Store novels, chapters, and download jobs in IndexedDB. Read saved chapters, navigate previous/next, and see per-novel reading progress.
- Use Supabase email/password auth to sync text novels, chapters, bookmarks, and reading progress across browsers. IndexedDB databases are separated by authenticated user and remain the offline cache.
- Use a warm paper-and-ink theme, generated covers, library filtering/sorting, and reader typography/theme controls.
- Use the responsive PWA shell and browser's storage status. Offline access requires a prior online visit and stored chapters.

See the [user guide](./docs/USER_GUIDE.md) for workflows and limitations, [deployment guide](./docs/DEPLOYMENT.md) for builds and hosting, and [manual QA checklist](./docs/MANUAL_QA.md) for browser-only checks.

## Demo script

1. Start the Development server and open the landing page. Sign in or create an account (confirm the email first if confirmation is enabled).
2. Open **Add Novel**, enter `https://demo.local/novels/lantern`, and resolve the Development-only 30-chapter fixture.
3. Download all chapters and show progress, then open a saved chapter and change the reading position.
4. Rename the novel, add a bookmark note, and show that the cloud sync status updates.
5. Open a second browser profile with the same account to demonstrate cloud sync; use Settings to sign out and return to the sign-in page.

The demo source is Development-only and is not available in a Production deployment.

## API

- `POST /api/novels/resolve` with `{ "url": "https://www.gutenberg.org/ebooks/84" }`
- `POST /api/chapters/fetch` with `{ "sourceName": "gutenberg", "chapter": { ... } }`

Default allowed remote hosts include `gutenberg.org`, `www.gutenberg.org`, `en.wikisource.org`, `www.wikisource.org`, `en.wikipedia.org`, and `www.wikipedia.org`. Wikisource and Wikipedia use `/wiki/<Title>` HTML pages, not MediaWiki API routes. Robots handling is fail-closed for unreachable, timeout, 5xx, redirect, and indeterminate responses; 404/410 means no rules. Requests to private, loopback, and unsafe unresolved addresses are rejected.

The optional `GenericArticleSource` has no site entries by default. Enabling a site requires adding its exact host to the allowlist and recording the site owner's written permission for automated personal use in `permissionNote`; see [DEPLOYMENT.md](./docs/DEPLOYMENT.md).

## Supabase security

The browser uses Supabase Auth and PostgREST directly over HTTPS. The Supabase project API URL and anon key are public configuration returned by `/api/config` from `Supabase__Url` and `Supabase__AnonKey`; keep production values in host environment variables and local development values in .NET user-secrets. Do not put a PostgreSQL connection string or database password in `Supabase__Url`; this app never connects directly to the database. The anon key is public by design: row-level security in [`supabase/schema.sql`](./supabase/schema.sql) is the data boundary. Every table has RLS policies scoped to `auth.uid()`. Never add, store, or expose a `service_role` key in this app. Image archive page Blobs remain local because the cloud schema stores text chapter content.

## Tests and CSS

From the solution directory:

```powershell
dotnet test .\NovelReader.sln
Set-Location .\src\NovelReader.Client
npm run test:import
npm run css:build
```

## Docker

From the solution directory:

```powershell
docker build -t novel-reader .
docker run --rm -p 8080:8080 novel-reader
```

Open http://localhost:8080. Public deployments must use HTTPS for service-worker offline support and PWA installation. See [DEPLOYMENT.md](./docs/DEPLOYMENT.md) for configuration and hosting details.

## Solution layout

- `src/NovelReader.Server` — host, scraping, and `/api`
- `src/NovelReader.Client` — Blazor UI, IndexedDB, local import, and PWA assets
- `src/NovelReader.Shared` — DTOs and `INovelSource`
- `tests/NovelReader.Tests` — .NET unit and component tests

## Key packages

- **AngleSharp** — parse source HTML and sanitize remote chapter markup.
- **JSZip** — read local EPUB and image archives in the browser; no additional package was needed for image support.
- **idb** — IndexedDB wrapper, bundled locally with esbuild.
- **Tailwind CSS / `@tailwindcss/cli`** — local CSS build, no CDN.
- **`@fontsource/lora` and `@fontsource/inter`** — SIL Open Font licensed typography copied into `wwwroot/fonts` at build time; no font CDN request.
- **bUnit** — Blazor component tests.
- **LinkeDOM** and **fake-indexeddb** — DOM and IndexedDB test environments for local import tests.
