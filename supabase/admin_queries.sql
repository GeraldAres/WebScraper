-- Read-only account administration queries for the Supabase SQL Editor.
-- These return account/profile metadata and aggregate counts, never novel contents.

-- Total registered users with a profile.
select count(*) as registered_users
from public.profiles;

-- Signups per day, newest first.
select created_at::date as signup_date, count(*) as signups
from public.profiles
group by created_at::date
order by signup_date desc;

-- Each user's novel and chapter counts.
select
    profile.id as user_id,
    profile.display_name,
    profile.email,
    count(distinct novel.id) as novel_count,
    count(chapter.id) as chapter_count
from public.profiles profile
left join public.novels novel on novel.user_id = profile.id
left join public.chapters chapter on chapter.novel_id = novel.id
group by profile.id, profile.display_name, profile.email
order by novel_count desc, chapter_count desc, profile.created_at desc;

-- Most recent successful sign-ins recorded by the auth.users trigger/client profile update.
select id as user_id, display_name, email, last_sign_in_at
from public.profiles
order by last_sign_in_at desc nulls last
limit 100;

-- Approximate row storage by user. Content bytes are counted, not returned.
select
    profile.id as user_id,
    profile.display_name,
    profile.email,
    coalesce(sum(pg_column_size(chapter.content)), 0) as chapter_content_bytes,
    count(distinct novel.id) as novel_count,
    count(chapter.id) as chapter_count
from public.profiles profile
left join public.novels novel on novel.user_id = profile.id
left join public.chapters chapter on chapter.novel_id = novel.id
group by profile.id, profile.display_name, profile.email
order by chapter_content_bytes desc;
