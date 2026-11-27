# Progress

## Step 1: Reader compile fix

Done:
- Fixed the Reader compile issue by converting saved chapters to an ordered `List<StoredChapter>` before using `FindIndex`.
- Saved chapters are now ordered by `Index`, with `ChapterId` as a deterministic tie-breaker.
- `.gitignore` already excludes `bin/`, `obj/`, and `node_modules/`.

Next:
- Upgrade AngleSharp to a patched package version.

Known issues:
- AngleSharp 1.3.0 currently reports NU1902.
- PWA offline shell caching has not yet been fully verified.
- Wikisource and local EPUB/TXT import are not implemented.
- Robots and host-rate-limit hardening remain pending.

Validation:
- `dotnet clean NovelReader.sln` succeeded.
- `dotnet build NovelReader.sln` succeeded with 0 errors and 4 NU1902 warnings for AngleSharp 1.3.0.
- `dotnet test NovelReader.sln` passed all 29 tests.
