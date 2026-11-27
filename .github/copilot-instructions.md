# Web Novel Offline Reader - Project Instructions

## Spec

- Build a .NET 10 Blazor Web App using Interactive WebAssembly globally.
- ASP.NET Core minimal APIs provide server-side scraping and proxying.
- Use Tailwind CSS through the npm CLI, bundled locally in `wwwroot/css`; do not use CDN or CSS-in-JS.
- Use IndexedDB through the thin `offline-db.js` interop module and the locally bundled `idb` package.
- Use PWA manifest and service worker shell caching.
- Use xUnit and bUnit for tests.
- Deploy through the Dockerfile and deployment documentation.

## Structure

- `src/NovelReader.Server`: host and minimal APIs.
- `src/NovelReader.Client`: Blazor WebAssembly UI and browser storage.
- `src/NovelReader.Shared`: DTOs and source contracts.
- `tests/NovelReader.Tests`: unit and component tests.
- Organize server and client code by feature. Use DI, async/await, and nullable reference types.

## Core Features

- Resolve public-domain novel URLs and show metadata, cover, and chapters.
- Download one chapter, an indexed range, or all chapters.
- Store novels, individual chapters, and jobs in separate IndexedDB stores.
- Request persistent browser storage.
- Read downloaded chapters offline with previous/next navigation and chapter list.
- Download with progress, three-attempt exponential-backoff retry, skip-on-failure, skipped summary, and retry-skipped.
- Respect per-host delay and jitter, User-Agent, robots.txt, and concurrency limits.
- Support later local EPUB/TXT import without changing the out-of-scope account/export/update features.

## Sources

- Implement `INovelSource` in Shared/Server contracts with `Name`, `CanHandle`, metadata, chapter list, and chapter content methods.
- Register sources through DI.
- Phase 1 supports only Gutenberg and later Wikisource.
- Allow only configured hostnames and reject private, loopback, and unresolved unsafe addresses.
- Never implement login, paywall, protection bypass, or paid/locked content behavior.

## API

- `POST /api/novels/resolve` with `{ url }`.
- `POST /api/chapters/fetch` with `{ sourceName, chapterRef }`.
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
- Provide Library, Add Novel, Novel Detail, Reader, and Settings pages.

## Not in Scope

Do not implement export, search/tags, update checks, resume downloads, multi-novel queues, text cleanup beyond sanitization, accounts, cross-device sync, or non-Phase-1 sources.

## Quality Rules

- Make precise surgical changes and preserve working behavior.
- Add focused tests for changed behavior.
- Keep functions small and remove no-op/dead code.
- Never add TODO placeholders to finished work.
- Never hardcode secrets.
- Update `docs/PROGRESS.md` at the end of every numbered implementation step.
