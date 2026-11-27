# Progress

## Step 1: Reader compile fix

Done:
- Fixed the Reader compile issue by converting saved chapters to an ordered `List<StoredChapter>` before using `FindIndex`.
- Saved chapters are now ordered by `Index`, with `ChapterId` as a deterministic tie-breaker.
- `.gitignore` already excludes `bin/`, `obj/`, and `node_modules/`.

Validation:
- `dotnet clean NovelReader.sln` succeeded.
- `dotnet build NovelReader.sln` succeeded with 0 errors.
- `dotnet test NovelReader.sln` passed 29/29 tests.

## Step 2: AngleSharp upgrade

Done:
- Upgraded AngleSharp from 1.3.0 to 1.11.0.
- Rebuilt and ran tests without NU1902 warnings.

## Step 3: Per-host request concurrency

Done:
- Replaced delay-only waiting with an `AcquireAsync` lease that holds one semaphore permit until the HTTP request completes.
- Added tests for same-host sequential access, held lease lifetime, and different-host parallel access.

## Step 4: Robots.txt hardening

Done:
- Added DNS and allowlist validation to robots.txt fetching.
- Added a configurable 5-second robots timeout.
- Defined 404/410 as no policy and unreachable, timeout, 5xx, redirect, and indeterminate failures as fail-closed blocks.
- Documented the policy in README.

## Step 5: PWA offline shell

Done:
- Set global WebAssembly rendering to `prerender: false`.
- Added `/library`, `/novel/{SourceName}/{Id}`, and `/reader/{SourceName}/{NovelId}/{ChapterId}` route aliases.
- Expanded service-worker shell and navigation fallback caching.
- Added post-load caching of same-origin framework and static resource entries.

Decision:
- Non-prerendered global WebAssembly is the safer shell strategy because it lets the service worker serve one cached host document for route reloads without relying on server-rendered route HTML.

## Step 6: Phase 3 job and download verification

Done:
- Added IndexedDB job retrieval and an interrupted-job marker for jobs left running after reload.
- Added an interrupted-download notice to Novel Detail.
- Verified retry, max-three attempts, exponential backoff, skip continuation, and retry-skipped behavior through tests.
- Preserved existing Library and Novel Detail data flows.

## Step 7: Import placeholder removal

Done:
- Removed the local import section and all user-visible Phase 4 placeholder text from Add Novel.

## Known issues

- Browser automation and airplane-mode visual QA were not available in this pass.
- Responsive visual QA at 360, 768, 1280, and 1920px is not yet recorded.
- Wikisource and local EPUB/TXT import remain Phase 4 work and are intentionally unfinished.

## Final validation

- `dotnet build NovelReader.sln`: succeeded with 0 warnings and 0 errors.
- `dotnet test NovelReader.sln`: 32 passed, 0 failed.
- Tailwind CSS build: succeeded.
