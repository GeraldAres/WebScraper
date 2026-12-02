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

## Final validation

- `dotnet clean .\NovelReader.sln -c Release` — passed.
- `dotnet build .\NovelReader.sln -c Release` — passed with 0 warnings and 0 errors.
- `dotnet test .\NovelReader.sln -c Release` — passed, 46/46 tests (full build-enabled test run).
- `npm run test:import` — passed, 8/8 tests.
- `npm run css:build` — passed.
- Live `/robots.txt` behavior was checked for the Wikimedia paths before implementation; no live scraping tests or real-browser checks were run.

## Known issues / unverified

- Real-browser airplane-mode, installation, keyboard/touch-only, storage-quota, and 360/768/1280/1920 px viewport checks remain unchecked in `docs/MANUAL_QA.md`.
- Wikimedia, generic-source, and local-import automated tests use saved fixtures; no live source scraping test was run. Generic-site selectors still require deployment-specific verification against an approved site.
- Local imported EPUB/TXT/image data remains subject to each browser's IndexedDB quota and persistent-storage policy.
