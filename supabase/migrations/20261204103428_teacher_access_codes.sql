-- =====================================================================================
-- Scam Sense: teacher access codes. Run after 20261128101505_question_requests.sql. Safe to run again.
--
-- What it changes
--   teacher_access_codes   single-use codes that an admin generates in the game (CLASSROOM > TEACHER CODES).
--                          A code works once: redeeming it gives the account the Teacher role, links the
--                          account to the code and marks the code Used, in one transaction.
--   user_roles             gains access_code_id: the code a teacher registered with (null for teachers who
--                          were made teachers before this migration).
--   claim_teacher_role     now accepts ONLY teacher access codes. The older multi-use teacher_invites path is
--                          retired (the table is kept for its history; add_teacher_invite is dropped), so
--                          the Teacher role has exactly one way in.
--
-- Who can do what
--   * Admins (a row in content_admins, never a guest): generate, list, revoke and delete codes, through the
--     admin_* functions below. Each function checks is_content_admin() on the server.
--   * Signed-in accounts (never guests): redeem a code with claim_teacher_role(p_code).
--   * Nobody can read or write teacher_access_codes or user_roles directly from the game: Row Level Security
--     is on with no write policies, and the table grants are revoked. The role is never read from user
--     metadata, so editing an account's metadata can't make it a teacher.
--
-- Status of a code (derived, never stored): used > revoked > expired > unused.
-- Codes are 12 characters from a 32-character alphabet without look-alikes (0/O, 1/I): 60 random bits,
-- shown as XXXX-XXXX-XXXX. They are stored as written so the admin can copy them again; only admins can read them.
-- =====================================================================================

create table if not exists public.teacher_access_codes (
  id          uuid primary key default gen_random_uuid(),
  code        text not null unique check (code ~ '^[A-HJ-NP-Z2-9]{12}$'),
  note        text check (note is null or char_length(note) <= 80),       -- who it is for, e.g. "Ms. Santos"
  created_by  uuid references auth.users (id) on delete set null,
  created_at  timestamptz not null default now(),
  expires_at  timestamptz,                                                  -- null = never expires
  revoked_at  timestamptz,
  revoked_by  uuid references auth.users (id) on delete set null,
  used_by     uuid references auth.users (id) on delete set null,
  used_at     timestamptz,
  constraint teacher_access_codes_used_or_revoked check (used_at is null or revoked_at is null),
  constraint teacher_access_codes_used_has_user check (used_at is not null or used_by is null)
);
create index if not exists teacher_access_codes_created_idx on public.teacher_access_codes (created_at desc);
create unique index if not exists teacher_access_codes_used_by_idx on public.teacher_access_codes (used_by) where used_by is not null;

alter table public.user_roles add column if not exists access_code_id uuid
  references public.teacher_access_codes (id) on delete set null;

alter table public.teacher_access_codes enable row level security;
revoke all on public.teacher_access_codes from public, anon, authenticated;
-- No policies: the table is reachable only through the security definer functions below.

-- ---------- Helpers ----------

-- Upper case, without spaces or dashes: "abcd-efgh-jkmn" -> "ABCDEFGHJKMN".
create or replace function public.normalize_teacher_code(p_code text) returns text
language sql immutable set search_path = '' as $$
  select upper(regexp_replace(coalesce(p_code, ''), '[\s-]', '', 'g'));
$$;

create or replace function public.teacher_code_status(c public.teacher_access_codes) returns text
language sql stable set search_path = '' as $$
  select case when c.used_at is not null then 'used'
              when c.revoked_at is not null then 'revoked'
              when c.expires_at is not null and c.expires_at <= now() then 'expired'
              else 'unused' end;
$$;

-- 12 random characters. gen_random_bytes is cryptographically random (pgcrypto); 256 % 32 = 0, so no bias.
create or replace function public.new_teacher_code() returns text
language plpgsql volatile set search_path = '' as $$
declare
  alphabet constant text := 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  b bytea := extensions.gen_random_bytes(12);
  code text := '';
begin
  for i in 0..11 loop
    code := code || substr(alphabet, (get_byte(b, i) % 32) + 1, 1);
  end loop;
  return code;
end $$;

create or replace function public.require_content_admin() returns void
language plpgsql stable security definer set search_path = '' as $$
begin
  if not public.is_content_admin() then
    raise exception 'Only admins can manage teacher codes.' using errcode = '42501';
  end if;
end $$;

-- ---------- Admin functions ----------

-- Creates one code. p_valid_days: 1-365, or null for a code that never expires. Returns the new row.
create or replace function public.admin_generate_teacher_code(p_valid_days integer default 30, p_note text default null)
returns jsonb
language plpgsql volatile security definer set search_path = '' as $$
declare
  r public.teacher_access_codes;
  n text := nullif(btrim(coalesce(p_note, '')), '');
begin
  perform public.require_content_admin();
  if p_valid_days is not null and (p_valid_days < 1 or p_valid_days > 365) then
    raise exception 'A code is valid for 1 to 365 days.' using errcode = '22023';
  end if;
  if n is not null and char_length(n) > 80 then
    raise exception 'Keep the note under 80 characters.' using errcode = '22023';
  end if;
  for attempt in 1..5 loop
    begin
      insert into public.teacher_access_codes (code, note, created_by, expires_at)
      values (public.new_teacher_code(), n, auth.uid(),
              case when p_valid_days is null then null else now() + make_interval(days => p_valid_days) end)
      returning * into r;
      exit;
    exception when unique_violation then
      if attempt = 5 then raise; end if;   -- 60 random bits: a repeat is practically impossible
    end;
  end loop;
  return jsonb_build_object('ok', true, 'id', r.id, 'code', r.code, 'status', 'unused',
                            'created_at', r.created_at, 'expires_at', r.expires_at, 'note', r.note);
end $$;

-- Every code, newest first, optionally only one status (unused / used / expired / revoked; '' = all).
create or replace function public.admin_teacher_codes(p_status text default '') returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare
  f text := lower(btrim(coalesce(p_status, '')));
begin
  perform public.require_content_admin();
  if f not in ('', 'unused', 'used', 'expired', 'revoked') then
    raise exception 'Unknown status filter.' using errcode = '22023';
  end if;
  return coalesce((
    select jsonb_agg(x.j order by x.created_at desc, x.id)
      from (select c.id, c.created_at,
                   jsonb_build_object(
                     'id', c.id, 'code', c.code, 'note', c.note, 'status', public.teacher_code_status(c),
                     'created_at', c.created_at, 'expires_at', c.expires_at, 'revoked_at', c.revoked_at, 'used_at', c.used_at,
                     'created_by_name', coalesce(pc.display_name, ''),
                     'teacher_id', c.used_by,
                     'teacher_name', case when c.used_at is null then ''
                                          when c.used_by is null then '(deleted account)'
                                          else coalesce(nullif(pt.display_name, ''), 'Teacher') end,
                     'teacher_email', coalesce(ut.email, '')) as j
              from public.teacher_access_codes c
              left join public.profiles pc on pc.id = c.created_by
              left join public.profiles pt on pt.id = c.used_by
              left join auth.users ut on ut.id = c.used_by
             where f = '' or public.teacher_code_status(c) = f) x), '[]'::jsonb);
end $$;

-- Revokes a code nobody has used yet (unused or expired). Used codes stay as the record of the teacher's registration.
create or replace function public.admin_revoke_teacher_code(p_id uuid) returns jsonb
language plpgsql volatile security definer set search_path = '' as $$
declare
  c public.teacher_access_codes;
begin
  perform public.require_content_admin();
  select * into c from public.teacher_access_codes where id = p_id for update;
  if not found then return jsonb_build_object('ok', false, 'error', 'That code no longer exists.'); end if;
  if c.used_at is not null then return jsonb_build_object('ok', false, 'error', 'This code was already used, so it can''t be revoked.'); end if;
  if c.revoked_at is not null then return jsonb_build_object('ok', true, 'status', 'revoked'); end if;
  update public.teacher_access_codes set revoked_at = now(), revoked_by = auth.uid() where id = p_id;
  return jsonb_build_object('ok', true, 'status', 'revoked');
end $$;

-- Deletes a code that was never used. A used code is kept: it links the teacher to the code they registered with.
create or replace function public.admin_delete_teacher_code(p_id uuid) returns jsonb
language plpgsql volatile security definer set search_path = '' as $$
declare
  c public.teacher_access_codes;
begin
  perform public.require_content_admin();
  select * into c from public.teacher_access_codes where id = p_id for update;
  if not found then return jsonb_build_object('ok', true); end if;
  if c.used_at is not null then
    return jsonb_build_object('ok', false, 'error', 'Used codes are kept as the record of the teacher''s registration. They can''t be deleted.');
  end if;
  delete from public.teacher_access_codes where id = p_id;
  return jsonb_build_object('ok', true);
end $$;

-- ---------- Redeeming a code (any signed-in account, never a guest) ----------

-- Replaces the earlier version: only teacher_access_codes are accepted. Returns {ok, role} or {ok:false, error}.
create or replace function public.claim_teacher_role(p_code text) returns jsonb
language plpgsql volatile security definer set search_path = '' as $$
declare
  uid uuid := auth.uid();
  norm text := public.normalize_teacher_code(p_code);
  c public.teacher_access_codes;
  fails integer;
begin
  if uid is null then raise exception 'Sign in first.' using errcode = '42501'; end if;
  if coalesce((auth.jwt() ->> 'is_anonymous')::boolean, false)
     or exists (select 1 from auth.users u where u.id = uid and u.is_anonymous) then
    return jsonb_build_object('ok', false, 'error', 'Guests can''t be teachers. Create an account first.');
  end if;
  if public.is_teacher() then return jsonb_build_object('ok', true, 'role', 'teacher'); end if;

  select count(*) into fails from public.classroom_attempts
   where user_id = uid and kind = 'invite' and at > now() - interval '15 minutes';
  if fails >= 5 then
    return jsonb_build_object('ok', false, 'error', 'Too many wrong codes. Wait 15 minutes and try again.');
  end if;

  if norm !~ '^[A-HJ-NP-Z2-9]{12}$' then
    insert into public.classroom_attempts (user_id, kind) values (uid, 'invite');
    return jsonb_build_object('ok', false, 'error', 'That teacher code isn''t valid. Teacher codes have 12 letters and numbers, like ABCD-EFGH-JKMN.');
  end if;

  -- Lock the row so two accounts can't redeem the same code at the same moment.
  select * into c from public.teacher_access_codes where code = norm for update;
  if not found then
    insert into public.classroom_attempts (user_id, kind) values (uid, 'invite');
    return jsonb_build_object('ok', false, 'error', 'That teacher code isn''t valid. Check it with your admin.');
  end if;
  if c.used_at is not null then
    insert into public.classroom_attempts (user_id, kind) values (uid, 'invite');
    return jsonb_build_object('ok', false, 'error', 'That teacher code was already used. Ask your admin for a new one.');
  end if;
  if c.revoked_at is not null then
    insert into public.classroom_attempts (user_id, kind) values (uid, 'invite');
    return jsonb_build_object('ok', false, 'error', 'That teacher code was revoked. Ask your admin for a new one.');
  end if;
  if c.expires_at is not null and c.expires_at <= now() then
    insert into public.classroom_attempts (user_id, kind) values (uid, 'invite');
    return jsonb_build_object('ok', false, 'error', 'That teacher code has expired. Ask your admin for a new one.');
  end if;

  update public.teacher_access_codes set used_by = uid, used_at = now()
   where id = c.id and used_at is null and revoked_at is null;
  insert into public.user_roles (user_id, role, access_code_id) values (uid, 'teacher', c.id)
  on conflict (user_id) do update set role = 'teacher', granted_at = now(), access_code_id = excluded.access_code_id;
  -- A teacher isn't also a student in a class.
  update public.class_members set removed_at = now(), removed_by = 'student' where student_id = uid and removed_at is null;
  return jsonb_build_object('ok', true, 'role', 'teacher');
end $$;

-- ---------- Retire the old invite path ----------
-- add_teacher_invite made multi-use codes from the SQL editor. With it gone, claim_teacher_role (above) is the only
-- way to the Teacher role. Existing teachers keep their role.
drop function if exists public.add_teacher_invite(text, text, integer, integer);

-- ---------- Who may call what ----------
revoke execute on function public.normalize_teacher_code(text)                     from public, anon, authenticated;
revoke execute on function public.teacher_code_status(public.teacher_access_codes) from public, anon, authenticated;
revoke execute on function public.new_teacher_code()                               from public, anon, authenticated;
revoke execute on function public.require_content_admin()                          from public, anon, authenticated;
revoke execute on function public.admin_generate_teacher_code(integer, text)       from public, anon;
revoke execute on function public.admin_teacher_codes(text)                        from public, anon;
revoke execute on function public.admin_revoke_teacher_code(uuid)                  from public, anon;
revoke execute on function public.admin_delete_teacher_code(uuid)                  from public, anon;
revoke execute on function public.claim_teacher_role(text)                         from public, anon;

grant execute on function public.admin_generate_teacher_code(integer, text), public.admin_teacher_codes(text),
                          public.admin_revoke_teacher_code(uuid), public.admin_delete_teacher_code(uuid),
                          public.claim_teacher_role(text)
  to authenticated;
