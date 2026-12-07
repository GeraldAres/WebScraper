# Supabase account administration

This project intentionally has no in-app administrator page and never uses a `service_role` key. User data remains protected by row-level security; run the read-only aggregate queries with the Supabase SQL Editor when administrator visibility is needed.

## Dashboard locations

- **Authentication → Users** is the authoritative Auth account list. It shows registered identities and provider/confirmation status managed by Supabase Auth.
- **Table Editor → profiles** contains the application's profile copy: user ID, display name, email, account creation time, and most recent sign-in time. The signup trigger creates missing rows; an auth-user update trigger refreshes email/sign-in metadata; the client may also upsert only its own row under RLS.
- **SQL Editor → `supabase/admin_queries.sql`** provides read-only totals, daily signup counts, per-user novel/chapter counts, recent sign-ins, and approximate chapter-content bytes. It does not return chapter text.

Run [`supabase/schema.sql`](../supabase/schema.sql) first. It is idempotent and includes a backfill for Auth users without a profile. Run [`supabase/verify.sql`](../supabase/verify.sql) afterward to verify table presence and RLS policies. `profiles`, `novels`, `chapters`, `reading_progress`, and `bookmarks` each have owner-scoped policies; child rows additionally require ownership of their parent novel.

The admin queries are intended for the project owner in the SQL Editor. Do not copy a database password or `service_role` key into the app, client code, or repository.
