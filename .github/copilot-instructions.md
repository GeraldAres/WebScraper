# Web Novel Offline Reader - Project Instructions

## Spec

- Build a .NET 10 Blazor Web App using Interactive WebAssembly globally.
- ASP.NET Core minimal APIs provide server-side scraping and proxying.
- Use Tailwind CSS through the npm CLI, bundled locally in `wwwroot/css`; do not use CDN or CSS-in-JS.
- Use IndexedDB through the thin `offline-db.js` interop module and the locally bundled `idb` package.
- Use PWA manifest and service worker shell caching.
- Require Supabase authentication for all library, add, detail, reader, and settings routes; only landing, sign-in, and create-account are public. Use the existing `AuthService` and `AuthGuard`; never reintroduce guest/local-only mode.
- Keep IndexedDB as the offline source of truth in a separate database keyed by authenticated user ID; signed-in text libraries sync directly to Supabase Auth/PostgREST from the Blazor WASM client.
- Read only the public HTTPS Supabase project API URL and anon key from `/api/config`; never use a PostgreSQL connection string or database password in this app. Use environment variables in production and .NET user-secrets locally. RLS is mandatory on every table; never use/store `service_role`.
- Keep Supabase schema/policies in `supabase/schema.sql`. The server remains the only place that performs remote scraping.
- Signup sends display-name metadata. The `profiles` table is populated by the Auth trigger/backfill and updated only through safe, owner-scoped paths. Local novel IDs are source keys; `CloudId` holds the generated UUID used by relational cloud rows.
- Self-host Lora and Inter assets under `wwwroot/fonts`; do not load fonts, scripts, or styles from a CDN.
- Use xUnit and bUnit for tests.
- Deploy through the Dockerfile and deployment documentation.
- Trust forwarded headers only from explicitly configured proxy IPs or CIDRs; retain ASP.NET Core's loopback defaults and never clear the trusted-proxy checks to accept arbitrary client-supplied forwarding headers.

## Structure

- `src/NovelReader.Server`: host and minimal APIs.
- `src/NovelReader.Client`: Blazor WebAssembly UI and browser storage.
- `src/NovelReader.Shared`: DTOs and source contracts.
- `tests/NovelReader.Tests`: unit and component tests.
- Organize server and client code by feature. Use DI, async/await, and nullable reference types.

## Core Features

- Resolve supported novel/article URLs and show metadata, cover, and chapters.
- Download one chapter, an indexed range, or all chapters.
- Store novels, individual chapters, and jobs in separate IndexedDB stores.
- Merge authenticated cloud libraries into IndexedDB and queue offline deletions; use `updated_at` timestamps for progress conflicts.
- Keep image-import page Blobs device-local; the Supabase chapter schema stores text only.
- Request persistent browser storage.
- Read downloaded chapters offline with previous/next navigation and chapter list.
- Download with progress, three-attempt exponential-backoff retry, skip-on-failure, skipped summary, and retry-skipped.
- Respect per-host delay and jitter, User-Agent, robots.txt, and concurrency limits.
- Import EPUB/TXT files locally in the browser (20 MB limit) and CBZ/ZIP image archives (50 MB compressed, 200 MB unpacked; JPG/PNG/GIF/WebP). Use bundled JSZip, sanitize imported text HTML, and store image page Blobs in IndexedDB.
- Read local image chapters in single-page or vertical-scroll mode with keyboard and touch page navigation; include image storage in quota messaging.
- Show reading progress, offline status, browser storage usage/persistence status, and confirmation-based novel deletion.

## Sources

- Implement `INovelSource` in Shared/Server contracts with `Name`, `CanHandle`, metadata, chapter list, and chapter content methods.
- Register sources through DI.
- Remote sources are Gutenberg, robots-compliant Wikisource `/wiki/` HTML, and Wikipedia `/wiki/` HTML with CC BY-SA 4.0 attribution.
- `DemoSource` is registered only in Development and uses embedded local fixtures through the standard resolve/download/sanitizer flow.
- `GenericArticleSource` is disabled when `GenericArticleSource:Sites` is empty. Never preconfigure a real host; enabling a site requires written owner permission documented in `permissionNote` and the exact host in `Scraping:AllowedHosts`.
- Local EPUB/TXT/CBZ/ZIP import is browser-only and is not an `INovelSource`.
- Allow only configured hostnames and reject private, loopback, and unresolved unsafe addresses. Keep URL safety, robots checks, per-host rate limiting, and sanitization enabled for every remote source.
- Never implement paywall, protection bypass, or paid/locked content behavior.

## API

- `POST /api/novels/resolve` with `{ url }`.
- `POST /api/chapters/fetch` with `{ sourceName, chapter }`, where `chapter` is a `ChapterRef`.
- Sanitize chapter HTML to p, h1-h4, em, strong, br, blockquote, hr, ul/ol/li.
- Validate requests, log consistently, and return consistent ProblemDetails errors.

## UI

- Build a responsive AppShell shared by all pages.
- Mobile: single column, bottom or drawer navigation, 44px touch targets.
- Desktop: persistent sidebar and responsive library grid.
- Novel detail: metadata/download pane plus chapter list.
- Reader: centered prose, desktop sidebar or mobile drawer, sticky controls.
- Support Left/Right arrows, Escape, slash-to-filter, visible focus rings, and keyboard labels.
- Persist class-based dark mode.
- Provide public landing/sign-in/create-account pages plus protected Library, Add Novel, Novel Detail, Reader, and Settings pages.
- Add Novel supports remote lookup and browser-local EPUB/TXT/CBZ/ZIP import; once signed in, file import must work without network access.

## Not in Scope

Do not implement export, tags, update checks, resume downloads, multi-novel queues, text cleanup beyond sanitization, remote image scraping, or additional unconfigured sources.

## Quality Rules

- Make precise surgical changes and preserve working behavior.
- Add focused tests for changed behavior.
- Run the full .NET test suite and the local-import Node tests for changes affecting those areas; run the Tailwind build after client CSS changes.
- Keep real-browser offline, keyboard-only, and viewport checks in `docs/MANUAL_QA.md`; do not report them as automated verification.
- Keep functions small and remove no-op/dead code.
- Never add TODO placeholders to finished work.
- Never hardcode secrets.
- Update `docs/PROGRESS.md` at the end of every numbered implementation step.
- Keep `docs/DEPLOYMENT.md` and `docs/RUBRIC_CHECKLIST.md` aligned with implemented configuration; distinguish automated results from live-host and browser checks that still need manual verification.
