-- Run this script in the Supabase SQL editor. All user data is protected by RLS.
create table if not exists public.profiles (
    id uuid primary key references auth.users (id) on delete cascade,
    display_name text,
    email text,
    created_at timestamptz not null default now(),
    last_sign_in_at timestamptz
);

alter table public.profiles add column if not exists email text;
alter table public.profiles add column if not exists last_sign_in_at timestamptz;

create table if not exists public.novels (
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references auth.users (id) on delete cascade,
    title text not null,
    author text,
    cover_url text,
    source_name text not null,
    source_id text not null,
    source_url text not null,
    is_local_import boolean not null default false,
    created_at timestamptz not null default now(),
    updated_at timestamptz not null default now(),
    unique (user_id, source_name, source_id)
);

create table if not exists public.chapters (
    id uuid primary key default gen_random_uuid(),
    novel_id uuid not null references public.novels (id) on delete cascade,
    user_id uuid not null references auth.users (id) on delete cascade,
    chapter_index integer not null check (chapter_index >= 0),
    source_name text not null default '',
    source_novel_id text not null default '',
    source_chapter_id text not null default '',
    title text not null,
    content text not null default '',
    created_at timestamptz not null default now(),
    unique (novel_id, chapter_index)
);

-- Preserve source identifiers so a cloud chapter can still be fetched from its original source.
alter table public.chapters add column if not exists source_name text not null default '';
alter table public.chapters add column if not exists source_novel_id text not null default '';
alter table public.chapters add column if not exists source_chapter_id text not null default '';

create table if not exists public.reading_progress (
    user_id uuid not null references auth.users (id) on delete cascade,
    novel_id uuid not null references public.novels (id) on delete cascade,
    chapter_index integer not null default 0 check (chapter_index >= 0),
    scroll_position double precision not null default 0 check (scroll_position >= 0),
    updated_at timestamptz not null default now(),
    primary key (user_id, novel_id)
);

create table if not exists public.bookmarks (
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references auth.users (id) on delete cascade,
    novel_id uuid not null references public.novels (id) on delete cascade,
    chapter_index integer not null check (chapter_index >= 0),
    note text not null default '',
    created_at timestamptz not null default now()
);

comment on table public.profiles is 'Non-sensitive profile metadata for an authenticated reader.';
comment on table public.novels is 'A reader-owned cloud copy of novel metadata.';
comment on table public.chapters is 'Chapter metadata and downloaded text/HTML owned by a reader.';
comment on table public.reading_progress is 'Last-read position, merged by updated_at.';
comment on table public.bookmarks is 'Reader-owned chapter bookmarks and notes.';
comment on column public.chapters.content is 'Sanitized downloaded HTML, or empty when only chapter metadata is available.';

create index if not exists novels_user_id_idx on public.novels (user_id);
create index if not exists chapters_user_id_idx on public.chapters (user_id);
create index if not exists chapters_novel_index_idx on public.chapters (novel_id, chapter_index);
create index if not exists reading_progress_novel_id_idx on public.reading_progress (novel_id);
create index if not exists bookmarks_user_id_idx on public.bookmarks (user_id);
create index if not exists bookmarks_novel_id_idx on public.bookmarks (novel_id);

create or replace function public.create_profile_for_new_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
    insert into public.profiles (id, display_name, email, created_at, last_sign_in_at)
    values (
        new.id,
        coalesce(new.raw_user_meta_data ->> 'display_name', ''),
        new.email,
        new.created_at,
        new.last_sign_in_at
    )
    on conflict (id) do nothing;
    return new;
end;
$$;

create or replace function public.update_profile_from_auth_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
    insert into public.profiles (id, display_name, email, created_at, last_sign_in_at)
    values (
        new.id,
        coalesce(new.raw_user_meta_data ->> 'display_name', ''),
        new.email,
        new.created_at,
        new.last_sign_in_at
    )
    on conflict (id) do update
    set email = excluded.email,
        last_sign_in_at = coalesce(excluded.last_sign_in_at, public.profiles.last_sign_in_at),
        display_name = coalesce(
            nullif(excluded.display_name, ''),
            public.profiles.display_name
        );
    return new;
end;
$$;

create or replace function public.set_novel_updated_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
    new.updated_at = now();
    return new;
end;
$$;

drop trigger if exists create_profile_after_signup on auth.users;
create trigger create_profile_after_signup
    after insert on auth.users
    for each row execute function public.create_profile_for_new_user();

drop trigger if exists update_profile_after_auth_change on auth.users;
create trigger update_profile_after_auth_change
    after update of email, last_sign_in_at, raw_user_meta_data on auth.users
    for each row execute function public.update_profile_from_auth_user();

insert into public.profiles (id, display_name, email, created_at, last_sign_in_at)
select
    users.id,
    coalesce(users.raw_user_meta_data ->> 'display_name', ''),
    users.email,
    users.created_at,
    users.last_sign_in_at
from auth.users users
on conflict (id) do update
set display_name = coalesce(
        nullif(public.profiles.display_name, ''),
        excluded.display_name
    ),
    email = excluded.email,
    last_sign_in_at = coalesce(
        excluded.last_sign_in_at,
        public.profiles.last_sign_in_at
    );

drop trigger if exists set_novel_updated_at_before_update on public.novels;
create trigger set_novel_updated_at_before_update
    before update on public.novels
    for each row execute function public.set_novel_updated_at();

alter table public.profiles enable row level security;
alter table public.novels enable row level security;
alter table public.chapters enable row level security;
alter table public.reading_progress enable row level security;
alter table public.bookmarks enable row level security;

drop policy if exists "profiles_select_own" on public.profiles;
create policy "profiles_select_own" on public.profiles for select to authenticated using (id = (select auth.uid()));
drop policy if exists "profiles_insert_own" on public.profiles;
create policy "profiles_insert_own" on public.profiles for insert to authenticated with check (id = (select auth.uid()));
drop policy if exists "profiles_update_own" on public.profiles;
create policy "profiles_update_own" on public.profiles for update to authenticated using (id = (select auth.uid())) with check (id = (select auth.uid()));
drop policy if exists "profiles_delete_own" on public.profiles;
create policy "profiles_delete_own" on public.profiles for delete to authenticated using (id = (select auth.uid()));

drop policy if exists "novels_select_own" on public.novels;
create policy "novels_select_own" on public.novels for select to authenticated using (user_id = (select auth.uid()));
drop policy if exists "novels_insert_own" on public.novels;
create policy "novels_insert_own" on public.novels for insert to authenticated with check (user_id = (select auth.uid()));
drop policy if exists "novels_update_own" on public.novels;
create policy "novels_update_own" on public.novels for update to authenticated using (user_id = (select auth.uid())) with check (user_id = (select auth.uid()));
drop policy if exists "novels_delete_own" on public.novels;
create policy "novels_delete_own" on public.novels for delete to authenticated using (user_id = (select auth.uid()));

drop policy if exists "chapters_select_own" on public.chapters;
create policy "chapters_select_own" on public.chapters for select to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "chapters_insert_own" on public.chapters;
create policy "chapters_insert_own" on public.chapters for insert to authenticated
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "chapters_update_own" on public.chapters;
create policy "chapters_update_own" on public.chapters for update to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ))
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "chapters_delete_own" on public.chapters;
create policy "chapters_delete_own" on public.chapters for delete to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));

drop policy if exists "reading_progress_select_own" on public.reading_progress;
create policy "reading_progress_select_own" on public.reading_progress for select to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "reading_progress_insert_own" on public.reading_progress;
create policy "reading_progress_insert_own" on public.reading_progress for insert to authenticated
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "reading_progress_update_own" on public.reading_progress;
create policy "reading_progress_update_own" on public.reading_progress for update to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ))
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "reading_progress_delete_own" on public.reading_progress;
create policy "reading_progress_delete_own" on public.reading_progress for delete to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));

drop policy if exists "bookmarks_select_own" on public.bookmarks;
create policy "bookmarks_select_own" on public.bookmarks for select to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "bookmarks_insert_own" on public.bookmarks;
create policy "bookmarks_insert_own" on public.bookmarks for insert to authenticated
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "bookmarks_update_own" on public.bookmarks;
create policy "bookmarks_update_own" on public.bookmarks for update to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ))
    with check (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));
drop policy if exists "bookmarks_delete_own" on public.bookmarks;
create policy "bookmarks_delete_own" on public.bookmarks for delete to authenticated
    using (user_id = (select auth.uid()) and exists (
        select 1 from public.novels n where n.id = novel_id and n.user_id = (select auth.uid())
    ));

grant select, insert, update, delete on public.profiles, public.novels, public.chapters,
    public.reading_progress, public.bookmarks to authenticated;
