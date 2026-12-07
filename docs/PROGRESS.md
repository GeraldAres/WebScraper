# Progress

## Accepted previous work (Steps 1–7)

- Fixed Reader saved-chapter ordering and `IReadOnlyList` indexing.
- Upgraded AngleSharp to 1.11.0.
- Held per-host concurrency leases through source and robots HTTP requests.
- Made robots handling fail closed for unreachable, timeout, 5xx, and indeterminate responses; 404/410 means no rules.
- Disabled prerendering for the global Interactive WebAssembly shell and added route aliases plus offline resource caching.
- Added interrupted download job marking and retry/skip behavior.
- Removed the unfinished import placeholder pending this pass.

## Part A: Wikisource HTML source — complete

- Replaced MediaWiki API calls with guarded `/wiki/<title>` article HTML requests.
- Discovers work subpages through article links and uses table-of-contents sections when the article has no subpages.
- Removes Wikisource navigation, edit controls, references, and active markup before applying the existing chapter sanitizer.
- Live robots.txt check on 2026-12-02: ordinary `/wiki/` article paths are not broadly disallowed; `/w/` and `/api/` are disallowed except explicitly listed paths. No disallowed path is bypassed.
- Updated saved HTML fixtures and tests; no live-network test is used by the default suite.
- Validation: Wikisource HTML tests pass 4/4 in Release.

## Numbered item 2: Development-only demo source — complete

- Registered `DemoSource` only when `IHostEnvironment.IsDevelopment()` and added `demo.local` to the Development-only host allowlist.
- Added two embedded original demo fixtures with 30 chapters each. Fixture chapters fail once or three times to exercise retries, skip, and retry-skipped.
- Demo resolution and chapter downloads use the normal API/source resolver and download-job flow, acquire the shared host rate limiter, and sanitize chapter HTML. They make no external requests.
- Validation: Demo source tests verify both 30-chapter works and transient/retry-skipped failure behavior.

## Numbered item 3: Wikipedia article source — complete

- Added Wikipedia hosts to the allowlist and a source that fetches only `/wiki/<Title>` article HTML through `ISourceHttpClient`.
- Splits articles into an introduction and top-level sections, removes navigation/references, and sanitizes chapter HTML.
- Persists article title, canonical URL, and CC BY-SA 4.0 attribution in `NovelMetadata`/`StoredNovel`; detail and reader views display it.
- Tests use saved HTML fixtures and verify attribution, chapter parsing, and that no `/w/` endpoints are requested.
- Validation: Wikipedia, Wikisource, Demo, and attribution mapping tests pass 12/12 in Release.

## Existing feature: Browser-local EPUB/TXT import — complete

- Added JSZip for local EPUB archive reading and an in-browser file picker/drag-and-drop UI (20 MB source-file limit).
- EPUB metadata and spine order are parsed from container.xml/OPF; chapter HTML passes the reader allowlist sanitizer.
- TXT import handles UTF-8/BOM, chapter/part/book and Roman numeral headings, with fixed-size fallback sections.
- Imported novels/chapters are saved transactionally in IndexedDB and marked as local imports; Library, Novel Detail, Reader, and deletion support them.
- Added Node tests using sample TXT/EPUB fixtures, LinkeDOM for DOM parsing tests, and fake-indexeddb for storage behavior.
- Validation: local import and IndexedDB tests pass 6/6 with `npm run test:import`.

## Numbered item 4: Local image chapters — complete

- Added browser-only CBZ/ZIP image import using the already bundled JSZip package; no package or CDN dependency was added.
- Imports are capped at 50 MB compressed and 200 MB unpacked. Supported JPG, PNG, GIF, and WebP files are naturally sorted; each folder becomes a chapter and root-level images become one chapter per file.
- Image page Blobs are committed with novel/chapter metadata in IndexedDB and removed with the novel. Added a single-page/vertical-scroll reader, arrow-key and horizontal-swipe page navigation, object-URL cleanup, and a near-quota warning in Settings.
- Validation: image archive ordering/size handling and Blob persistence/deletion are covered by `npm run test:import` (8/8 passed).

## Numbered item 5: Config-driven generic source — complete

- Added `GenericArticleSource` with per-host title, chapter-list, and content CSS selectors. `GenericArticleSource:Sites` is empty in the shipped appsettings, so the source is disabled by default.
- A site is enabled only with all selectors, a permission note explicitly documenting permission for automated personal use, and an exact host present in `Scraping:AllowedHosts`.
- Chapter links are restricted to the configured same host. All page fetches use `ISourceHttpClient`, preserving URL/DNS safety, robots.txt enforcement, and rate limiting; extracted HTML uses the existing sanitizer.
- Added fixture-based tests for configured selectors, sanitization, host filtering, and the required permission note. No live network is used and no host or package was added.
- Validation: GenericArticleSource tests pass 2/2 in Release.

## Part C: Reader behavior — implementation complete

- Previous/next and arrow-key navigation, Escape drawer closing, and slash-to-filter are implemented.
- Reading progress is stored per novel and shown by Library cards.
- Desktop chapter sidebar, mobile drawer, offline badge, and bounded prose column are present.
- Browser keyboard verification remains in the manual QA checklist.

## Part D: Accessibility, offline, responsive — implementation complete; manual browser verification pending

- Added storage usage/persistence display, confirmation-based novel deletion, offline action errors, quota messaging, accessible live status/error regions, heading fixes, and reduced-motion behavior.
- Added visible focus feedback when the visually hidden local-file input receives keyboard focus and explicit IndexedDB error states on Novel Detail.
- Service worker caches the app shell and captures loaded same-origin Blazor/static resources; client-side navigation routes share the cached shell.
- Airplane-mode, keyboard-only, and 360/768/1280/1920 viewport checks are listed in `docs/MANUAL_QA.md`; none are claimed as run.

## Part E: Documentation/deployment — complete

- Updated README, `docs/USER_GUIDE.md`, `docs/DEPLOYMENT.md`, and `docs/MANUAL_QA.md` for all five numbered items, including browser-only checks and generic-source permission requirements.
- Updated `.github/copilot-instructions.md` for current sources, local image storage/reading, development-only demo, and generic-source safeguards.

## Part F: Supabase cloud library — implementation added; live project setup pending

- Added an idempotent `supabase/schema.sql` with profiles, novels, chapters, reading progress, bookmarks, indexes, signup profile trigger, and RLS policies for all tables. Child-row policies also require an owned parent novel.
- Chose direct Supabase Auth/PostgREST REST calls from the Blazor WASM client instead of `supabase-csharp`: this keeps the browser integration on standard `HttpClient`/CORS and makes the public anon key and user bearer token explicit, with no server proxy for user data.
- Added `/api/config` backed only by `Supabase:Url` and `Supabase:AnonKey`, .NET user-secrets support, `.env.example`, and `.env` ignores. No Supabase values are stored in `appsettings.json`; never use a `service_role` key.
- Added email/password auth, persisted/refreshable sessions, protected routes, sync state, library/chapters/bookmarks/progress REST operations, IndexedDB pull/push, timestamp-based progress merge, and queued offline cloud operations.
- Added cloud metadata editing, confirmation-based cloud deletion, bookmark note create/edit/delete, and scroll-position persistence for the reader.
- Supabase account setup, real RLS behavior, email confirmation, cross-browser sync, and deployment remain unverified until a real Supabase project and hosting account are configured. Image archive Blobs remain device-local because the schema stores text chapter content.

## Part G: Client architecture and design — implementation added; final validation pending

- Added service contracts for auth, cloud library, offline storage, sync, downloads, theme, and toasts, registered the browser implementations through DI, and moved page dependencies toward interfaces.
- Added focused sync timestamp, auth session, and Supabase user-scope tests.
- Redesigned the Library as a responsive bookshelf with a hero, continue-reading shelf, curated Gutenberg starters, generated covers, filtering/sorting, and grid/list layouts.
- Added a warm paper-and-ink design system, local Lora/Inter font files copied from the SIL Open Font licensed `@fontsource` packages, reader theme/size/spacing/width controls, a scroll-progress indicator, saved scroll position, and accessible toast/status feedback.
- Final Release build, full .NET tests, JS tests, Tailwind build, real-browser console/viewport checks, and live Supabase checks are pending for this rubric pass.

## Final validation

- Updated the deployment guide for Render (primary) and Fly.io (alternative), environment configuration, trusted forwarded-header proxies, health/config checks, and post-deploy smoke tests.
- Added `docs/RUBRIC_CHECKLIST.md` to map implementation to the grading criteria and mark live/manual verification explicitly.
- Forwarded-header handling now retains the framework's loopback trust defaults and accepts additional proxy IPs/CIDRs only through explicit configuration; malformed configured entries fail startup.
- Fixed malformed `wwwroot/js/app.js` structure that prevented the global interop namespace from loading, added an IndexedDB-upgrade timeout/recovery message for stale app tabs, and added a `/novel/{id}` route that resolves saved novels to their canonical source route.
- Validation: final `dotnet clean` and Release `dotnet build` succeeded with 0 warnings and 0 errors; full Release `dotnet test --no-build` passed 50/50; `npm run test:import` passed 8/8; `node --check` passed for `app.js` and `offline-db.js`; `npm run css:build` completed successfully as part of the clean Release build.
- Browser smoke check on a fresh local origin: Library rendered, JS namespace initialized, no console errors or failed assets, and `/library`, `/novel/test`, `/novel/gutenberg/123`, `/reader/gutenberg/123/1`, and `/settings` returned HTTP 200 with appropriate empty/not-saved states. Health/config endpoints returned HTTP 200. A pre-existing open tab holding the old IndexedDB version was observed and now produces a clear recovery message rather than an indefinite spinner.
- Responsive browser sweep: 20 route/viewport combinations across `/library`, `/add`, `/novel/test`, `/reader/gutenberg/123/1`, and `/settings` at 360, 768, 1280, and 1920 px returned HTTP 200 with no horizontal overflow or console errors. Reader content with an actually saved chapter, offline mode, keyboard/touch use, and live authentication were not part of this empty-state sweep.
- Live `/robots.txt` behavior was checked for the Wikimedia paths before implementation; no live scraping tests were run. A local browser smoke check was performed as recorded above; the remaining manual QA list is still unchecked.

## Part H: Development Supabase config safety — complete

- Confirmed `.env` is ignored and not tracked by examining `.gitignore` and the Git index directly without invoking Git commands. `.env.example` contains placeholders only. Secret-pattern scans excluded `.env`; its values were not printed.
- Earlier config inspection found a local `Supabase__Url` value with a PostgreSQL scheme. It was not used as a database connection or returned by `/api/config`, and that process was stopped immediately. On 2026-12-07, the current local `/api/config` check reported a valid HTTPS Supabase URL and a non-empty public anon key; neither value was recorded here. Live authentication and RLS remain unverified.
- Hardened the Development `.env` loader to ignore non-HTTPS `Supabase__Url` values and the paired anon key, preserve higher-priority configuration, and avoid loading `.env` outside Development. Added isolated tests for allowlisting, invalid URL rejection, and Production behavior.
- Documented that `Supabase__Url` must be the HTTPS project API URL and must never contain a PostgreSQL connection string or database password.
- Post-hardening validation: clean Release build succeeded with 0 warnings/errors; full .NET tests passed 53/53; JS tests passed 8/8; JS syntax check and Tailwind build succeeded. The opt-in live RLS script was skipped as intended because `RUN_LIVE_TESTS` was not enabled. With isolated placeholder public settings (and no `.env` fallback), `/api/config` returned exactly `url` and `anonKey`, and the Settings page displayed sign-in/create-account controls; no credentials were submitted. Live SQL/RLS, sign-in against the actual project, and hosting remain unverified.

## Known issues / unverified

- Real-browser airplane-mode, installation, keyboard/touch-only, storage-quota, and 360/768/1280/1920 px viewport checks remain unchecked in `docs/MANUAL_QA.md`.
- Wikimedia, generic-source, and local-import automated tests use saved fixtures; no live source scraping test was run. Generic-site selectors still require deployment-specific verification against an approved site.
- Local imported EPUB/TXT/image data remains subject to each browser's IndexedDB quota and persistent-storage policy.
- Supabase project setup, live auth/RLS/second-browser CRUD, Render/Fly hosting, public HTTPS URL, and production console/network checks remain unverified without project credentials and hosting access.
- Do not inspect or reuse a PostgreSQL connection string or database password in this app. The `.env` URL must always be the HTTPS Supabase API URL; the application rejects invalid schemes.

## Current authentication and submission-readiness pass

- Removed guest access; landing, sign-in, and create-account are public, while library, add, novel, reader, and settings routes require an account and preserve a safe return URL.
- Added signup validation, confirmation-required messaging, own-profile updates, persistent sessions with refresh handling, account-scoped IndexedDB, and queued bookmark writes.
- Added profile trigger/backfill/admin read-only SQL, strengthened schema/RLS verification, and extended the opt-in live RLS check to include profiles and a 30-chapter novel with two users.
- Retained UUID cloud IDs and the existing novel-before-chapter upload flow; the server supplies the signed-in access token as bearer, owner ID, and 10-chapter batches.
- Validation: clean Release build succeeded with 0 warnings/errors; full Release `dotnet test --no-build` passed 57/57; `npm run test:import` passed 9/9; Tailwind CSS and JavaScript bundles built successfully; Node syntax checks passed for app.js, offline-db.js, and local-import.js. Local browser checks passed for landing/sign-in/create-account at 360, 768, 1280, and 1920 px, and signed-out redirects with return URLs for library, add, novel detail, reader, and settings; no console errors, warnings, or failed requests occurred on those checks. `/health` returned HTTP 200.
- Secret-pattern scan found no JWTs, service-role key formats, private-key blocks, password assignments, database connection strings with credentials, or common provider tokens in non-ignored source files. `.gitignore` excludes `.env` and `.env.*` while allowing `.env.example`, whose values are placeholders. Git commands were not run as requested, so whether any ignored file is already tracked could not be verified.
- Not verified: real signup/sign-in, live profile/RLS/CRUD behavior, cloud restoration, two-user browser isolation, signed-in/offline responsive behavior, or live hosted deployment. A safe invalid signup probe during the earlier diagnosis returned HTTP 422 for a too-short password; no account was created.
- Docker CLI was unavailable. Static review confirmed the Dockerfile's Node/.NET 10 build stage, ASP.NET 10 runtime, production environment, port 8080, and server entrypoint. It was not built or run; exact commands are documented in `docs/DEPLOYMENT.md`.
