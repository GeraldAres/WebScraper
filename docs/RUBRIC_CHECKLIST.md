# Grading rubric checklist

This checklist maps implemented work to the requested rubric. **Implemented** means code or configuration exists; it does not imply a real Supabase account, production host, or manual browser check has been exercised. Manual and externally provisioned items remain explicitly marked.

## UI/UX — 30%

| Rubric item | Implementation | Verification still needed |
| --- | --- | --- |
| Public landing/sign-in/create-account and protected app navigation | `Pages/Landing.razor`, `Pages/Account.razor`, `Components/AuthGuard.razor`, and shared layouts | Manually inspect route redirects, return URL, and account menu |
| Responsive across viewport sizes | Responsive Tailwind rules in `src/NovelReader.Client/Styles/app.css` | Signed-out public pages and auth redirects were checked at 360, 768, 1280, and 1920 px; signed-in and full-content states remain to be inspected using [`MANUAL_QA.md`](./MANUAL_QA.md) |
| Async feedback, validation, friendly errors | Loading/status UI in pages and service error handling under `src/NovelReader.Client/Services/` | Exercise slow, failed, offline, and invalid-input states in a real browser |
| Landing, continue shelf, suggested starting points, empty states | Public landing in `src/NovelReader.Client/Pages/Landing.razor`; library shelves in `Pages/Library.razor` | Check visual hierarchy and links in a browser |
| Cover-forward library, generated covers, progress, filters/sort, grid/list | Library and novel-card UI under `src/NovelReader.Client/Pages/` and `Components/` | Verify interactions, contrast, keyboard use, and narrow layouts |
| Novel detail and chapter actions | `src/NovelReader.Client/Pages/NovelDetail.razor` | Validate range boundaries and download states against real content |
| Reader controls and themes | `src/NovelReader.Client/Pages/Reader.razor` and `Styles/app.css` | Verify persisted position, keyboard shortcuts, drawer, and all themes |
| Motion and reduced motion | Tailwind/CSS styles in `src/NovelReader.Client/Styles/app.css` | Verify with OS reduced-motion enabled |
| Toasts, offline state, confirmation, accessibility | UI and services in `Components/`, `Pages/`, and `Services/` | Screen-reader, keyboard-only, and browser accessibility-tree checks |
| Logo, icons, PWA shell, self-hosted fonts | Client assets in `src/NovelReader.Client/wwwroot/`; local font build scripts in `Scripts/` | Confirm installability, icon requests, and offline launch on target browsers |

## Code quality / architecture — 30%

| Rubric item | Implementation | Verification still needed |
| --- | --- | --- |
| UI separated from data logic | Client `Models/`, `Services/`, `Components/`, `Pages/`, and `Layout/`; service interfaces are in `Services/ServiceContracts.cs` | Review any remaining page-specific data operations during maintenance |
| Required service boundaries and DI | Auth, cloud library, offline store, sync, downloads, toast, and theme contracts/implementations in `Services/` | Build and test results recorded in `PROGRESS.md` |
| Async/error handling and nullable safety | Async service/page operations and friendly error paths in `Services/` | Review production logs and error mapping during deployed use |
| No hardcoded Supabase secrets | `src/NovelReader.Server/Program.cs` serves public config from environment-backed configuration; `.env.example` contains placeholders | Check host environment and Supabase project key type before launch |
| Focused sync/auth/client-scope tests | `tests/NovelReader.Tests/SupabaseClientTests.cs` | Automated tests cannot replace live RLS validation |
| Package choices explained | README and progress notes explain Tailwind, local font packages, JSZip, and direct Supabase REST usage | None |

## Supabase — 25%

| Rubric item | Implementation | Verification still needed |
| --- | --- | --- |
| Schema, relations, indexes, profile signup/sign-in triggers and backfill | [`supabase/schema.sql`](../supabase/schema.sql) | Re-run idempotently in the target Supabase project and inspect results |
| RLS on every table and ownership policies | Policies in `supabase/schema.sql`, including child ownership through the parent novel | Test as two distinct users against the live API |
| Public anon key and no service-role usage | `/api/config` and browser Auth/PostgREST client in `src/NovelReader.Server/Program.cs` and `src/NovelReader.Client/Services/`; security model in `README.md` | Verify deployment environment values and network requests |
| Email/password auth, persistent session, refresh, sign-out, route guard | `Services/AuthService.cs`, `Components/AuthGuard.razor`, and `Pages/Account.razor` | Test confirmation, refresh, offline recovery, and sign-out with a real account |
| CRUD, merge, offline cache, progress conflict policy | Cloud and sync services in `src/NovelReader.Client/Services/`; per-user IndexedDB in `Scripts/offline-db.js` | Test create/read/update/delete, offline edits, progress conflict, and another browser against live Supabase |
| Bookmark operations and novel cascade | Cloud library service and Reader UI | Verify database cascade and RLS behavior live |
| Supabase project connected to deployed app | Not provisioned in this repository | **Manual/external:** configure project URL and anon key in hosting environment, then smoke-test |

## Deployment — 15%

| Rubric item | Implementation | Verification still needed |
| --- | --- | --- |
| Docker image and production host configuration | `Dockerfile`, server configuration, and [`DEPLOYMENT.md`](./DEPLOYMENT.md) | Build and run the actual image in the selected host |
| Health endpoint and public configuration endpoint | `/health` and `/api/config` in `src/NovelReader.Server/Program.cs` | Check both on the public deployment |
| HTTPS, HSTS, forwarded headers, Demo disabled in production | Server middleware and Development-only Demo registration in `src/NovelReader.Server/Program.cs` | Configure trusted ingress IP/CIDRs and verify HTTPS redirects on host |
| Sub-page refreshes | Razor component route endpoints are registered by `MapRazorComponents` in `src/NovelReader.Server/Program.cs` | Refresh `/library`, `/novel/<id>`, `/reader/<id>`, and `/settings` against the deployed host |
| Render primary and Fly.io alternative | Exact setup guidance and environment-variable names in [`DEPLOYMENT.md`](./DEPLOYMENT.md) | **Manual/external:** create host service and publish a public URL |
| Zero broken pages and console errors | No public deployment has been tested | **Manual:** inspect browser console and network panel after initial load, auth, offline use, and each page |
| Post-deploy end-to-end flows | Smoke-test checklist in [`DEPLOYMENT.md`](./DEPLOYMENT.md) | **Manual:** complete and record each item; no live account or hosting credentials were available |

## Final status

- Automated build and test outcomes are recorded in [`PROGRESS.md`](./PROGRESS.md) after the final validation pass.
- Automated local route/viewport smoke checks passed as recorded in [`PROGRESS.md`](./PROGRESS.md). Manual visual/accessibility checks, full-content reader behavior, service-worker/offline behavior, live Supabase RLS, and hosting checks are not claimed until completed and recorded in [`MANUAL_QA.md`](./MANUAL_QA.md).
- No live URL can be supplied until a Supabase project and Render or Fly.io service are created and configured.
