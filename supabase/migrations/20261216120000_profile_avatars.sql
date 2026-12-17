-- =====================================================================================
-- Scam Sense: profile pictures (avatars). Run after 20261206120000_question_validation.sql. Safe to run again.
--
-- What it changes
--   storage bucket "avatars"   PRIVATE bucket. One file per account: avatars/<user id>/avatar.jpg, a 256x256 JPG
--                              made by the game, at most 150 KB, image/jpeg only.
--   profiles                   gains has_avatar, avatar_updated_utc, avatar_public and avatar_blocked.
--   avatar_versions(p_ids)     for leaderboards: which of these players show a picture, and its version.
--
-- Who can do what
--   * Accounts (never guests) upload, replace and delete ONLY their own file (the path must be <their id>/avatar.jpg).
--     Guests and offline players keep their picture on their own PC; it is uploaded when the guest creates an account.
--   * The owner can always download their own picture.
--   * Any signed-in player (guest or account) can download another player's picture ONLY while its owner has turned
--     on "Show my photo on leaderboards" (avatar_public, off by default) and it isn't blocked. Turning the setting
--     off, or removing the photo, stops it loading for everyone else at once: the check runs on every download.
--   * avatar_blocked is for moderation: only the project owner (dashboard / service role) can set it. A blocked
--     picture is shown to nobody but its owner. The game can't change it.
--   * Nothing here is readable with the publishable key alone (role "anon").
-- =====================================================================================

-- ---------- 1. Bucket ----------
insert into storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
values ('avatars', 'avatars', false, 153600, array['image/jpeg'])
on conflict (id) do update
  set public = false, file_size_limit = 153600, allowed_mime_types = array['image/jpeg'];

-- ---------- 2. profiles: avatar columns ----------
alter table public.profiles add column if not exists has_avatar boolean not null default false;
alter table public.profiles add column if not exists avatar_updated_utc bigint not null default 0;
alter table public.profiles add column if not exists avatar_public boolean not null default false;
alter table public.profiles add column if not exists avatar_blocked boolean not null default false;
alter table public.profiles drop constraint if exists profiles_avatar_updated_utc_check;
alter table public.profiles add constraint profiles_avatar_updated_utc_check check (avatar_updated_utc >= 0);

-- The game may not unblock a picture, and a guest can't have (or share) a cloud picture.
-- Requests from the game carry a user id (auth.uid()); the dashboard and the service role don't, so they may set avatar_blocked.
create or replace function public.profiles_avatar_guard() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
  if (select auth.uid()) is not null then
    if tg_op = 'INSERT' then
      new.avatar_blocked := false;
    else
      new.avatar_blocked := old.avatar_blocked;
    end if;
    if exists (select 1 from auth.users u where u.id = new.id and u.is_anonymous) then
      new.has_avatar := false;
      new.avatar_public := false;
    end if;
  end if;
  return new;
end $$;
revoke execute on function public.profiles_avatar_guard() from public, anon, authenticated;
drop trigger if exists profiles_avatar_guard on public.profiles;
create trigger profiles_avatar_guard before insert or update on public.profiles
  for each row execute function public.profiles_avatar_guard();

-- ---------- 3. Is this file a picture its owner shares? (used by the storage read policy) ----------
create or replace function public.avatar_is_shared(p_name text) returns boolean
language sql stable security definer set search_path = '' as $$
  select exists (
    select 1 from public.profiles p
    where p.id::text = split_part(p_name, '/', 1)
      and p_name = p.id::text || '/avatar.jpg'
      and p.has_avatar and p.avatar_public and not p.avatar_blocked
  );
$$;
revoke execute on function public.avatar_is_shared(text) from public, anon;
grant execute on function public.avatar_is_shared(text) to authenticated;

-- ---------- 4. Storage policies (storage.objects already has Row Level Security on) ----------
drop policy if exists "avatars: account uploads own"  on storage.objects;
drop policy if exists "avatars: account replaces own" on storage.objects;
drop policy if exists "avatars: account deletes own"  on storage.objects;
drop policy if exists "avatars: read own or shared"   on storage.objects;

create policy "avatars: account uploads own" on storage.objects for insert to authenticated
  with check (bucket_id = 'avatars'
              and name = (select auth.uid())::text || '/avatar.jpg'
              and (select auth.jwt() ->> 'is_anonymous') = 'false');

create policy "avatars: account replaces own" on storage.objects for update to authenticated
  using      (bucket_id = 'avatars'
              and name = (select auth.uid())::text || '/avatar.jpg'
              and (select auth.jwt() ->> 'is_anonymous') = 'false')
  with check (bucket_id = 'avatars'
              and name = (select auth.uid())::text || '/avatar.jpg'
              and (select auth.jwt() ->> 'is_anonymous') = 'false');

create policy "avatars: account deletes own" on storage.objects for delete to authenticated
  using (bucket_id = 'avatars'
         and name = (select auth.uid())::text || '/avatar.jpg'
         and (select auth.jwt() ->> 'is_anonymous') = 'false');

create policy "avatars: read own or shared" on storage.objects for select to authenticated
  using (bucket_id = 'avatars'
         and (select auth.jwt() ->> 'is_anonymous') is not null
         and (name = (select auth.uid())::text || '/avatar.jpg' or public.avatar_is_shared(name)));

-- ---------- 5. Leaderboards: which players show a picture ----------
-- Returns only players who share their picture, and only its version (no names, no other profile data).
-- At most 200 ids per call.
create or replace function public.avatar_versions(p_ids uuid[])
returns table (user_id uuid, avatar_updated_utc bigint)
language sql stable security definer set search_path = '' as $$
  select p.id, p.avatar_updated_utc
  from public.profiles p
  where (select auth.uid()) is not null
    and cardinality(p_ids) <= 200
    and p.id = any (p_ids)
    and p.has_avatar and p.avatar_public and not p.avatar_blocked;
$$;
revoke execute on function public.avatar_versions(uuid[]) from public, anon;
grant execute on function public.avatar_versions(uuid[]) to authenticated;
