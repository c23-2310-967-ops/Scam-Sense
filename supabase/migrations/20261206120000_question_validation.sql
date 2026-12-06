-- =====================================================================================
-- Scam Sense: teacher and expert validation of questions, and the per-attempt draw.
-- Run after 20261128101505_question_requests.sql. Safe to run again.
--
-- Where the data lives
--   Each question's validation is kept in its content (question_bank.content -> 'validation'), in the same
--   shape as Assets/Resources/Content/question_bank.json, so the game, the editor and question_bank_history
--   all see it with no extra columns:
--     "validation": { "teacher": { status, reviewer, role, reviewerUserId, date, comments, ratings, document },
--                     "expert":  { ...same fields... } }
--   status is Pending, Approved, Needs Revision or Rejected. Missing = Pending. The two tracks are separate:
--   setting one never changes the other.
--   Each level's draw (how many Easy / Medium / Hard questions one attempt asks) is in content_levels.content -> 'draw'.
--
-- What it adds
--   question_validation_events  every verdict ever recorded (who, when, what), newest first.
--   question_playable()          the play rule: no Needs Revision / Rejected on either track, and at least one
--                                Approved (same as QuestionValidationRules.MeetsRule, EitherApproved).
--   set_question_validation()    the only way to change a verdict from the game:
--                                  * teacher track: a teacher records their OWN verdict (their name and user id are
--                                    filled in by the server); an admin may also record one from a signed paper form.
--                                  * expert track: admins only (they record the expert's signed form).
--   A guard trigger: ordinary saves, approved teacher requests and inserts cannot write validation. Inserts start
--   Pending on both tracks; when an edit changes the wording a reviewer saw (message, choices, answer, explanation,
--   feedback, sender, subject, link, background), both verdicts go back to Pending with a note.
--   get_content_bundle(): players get only playable questions (editors still get everything).
--   refresh_content_catalog(): a level's question count is its draw (what one attempt asks), not every question
--   in its pool, so submit_game_result() accepts the runs the game now sends.
--
-- Migrations, the SQL editor and the seed run without a signed-in user (auth.uid() is null): the guard leaves
-- them alone, so recorded paper-form verdicts can be loaded from the bank file.
-- =====================================================================================

-- ---------- Log ----------
create table if not exists public.question_validation_events (
  id             bigint generated always as identity primary key,
  question_id    text not null,
  track          text not null check (track in ('teacher', 'expert')),
  status         text not null check (status in ('Pending', 'Approved', 'Needs Revision', 'Rejected')),
  reviewer       text not null default '',
  role           text not null default '',
  comments       text not null default '',
  previous       jsonb,
  decided_by     uuid default auth.uid(),
  decided_at     timestamptz not null default now()
);
create index if not exists question_validation_events_q_idx on public.question_validation_events (question_id, decided_at desc);

alter table public.question_validation_events enable row level security;
drop policy if exists "question_validation_events: editors read" on public.question_validation_events;
create policy "question_validation_events: editors read" on public.question_validation_events for select to authenticated
  using (public.can_edit_content());
revoke all on public.question_validation_events from anon, authenticated;
grant select on public.question_validation_events to authenticated;

-- ---------- Helpers ----------
create or replace function public.validation_status(p_content jsonb, p_track text) returns text
language sql immutable set search_path = '' as $$
  select case lower(coalesce(p_content #>> array['validation', p_track, 'status'], ''))
           when 'approved' then 'Approved' when 'needs revision' then 'Needs Revision'
           when 'rejected' then 'Rejected' else 'Pending' end;
$$;

create or replace function public.question_playable(p_content jsonb) returns boolean
language sql immutable set search_path = '' as $$
  select public.validation_status(p_content, 'teacher') not in ('Needs Revision', 'Rejected')
     and public.validation_status(p_content, 'expert')  not in ('Needs Revision', 'Rejected')
     and (public.validation_status(p_content, 'teacher') = 'Approved' or public.validation_status(p_content, 'expert') = 'Approved');
$$;

create or replace function public.pending_validation() returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object(
    'teacher', jsonb_build_object('status', 'Pending', 'reviewer', '', 'role', '', 'reviewerUserId', '', 'date', '', 'comments', '', 'ratings', '', 'document', ''),
    'expert',  jsonb_build_object('status', 'Pending', 'reviewer', '', 'role', '', 'reviewerUserId', '', 'date', '', 'comments', '', 'ratings', '', 'document', ''));
$$;

-- ---------- Guard ----------
create or replace function public.question_bank_guard_validation() returns trigger
language plpgsql set search_path = '' as $$
declare
  today   text := to_char(now() at time zone 'Asia/Manila', 'YYYY-MM-DD');
  v       jsonb;
  t       text;
  rec     jsonb;
  changed boolean;
begin
  -- Migrations / SQL editor / seed (no signed-in user), and set_question_validation() itself.
  if auth.uid() is null or coalesce(current_setting('scamsense.validation_write', true), '') = 'on' then
    return new;
  end if;

  if tg_op = 'INSERT' then
    new.content := jsonb_set(new.content, '{validation}', public.pending_validation());
    new.content := new.content || jsonb_build_object('createdAt', today, 'updatedAt', today);
    return new;
  end if;

  -- UPDATE: validation and createdAt stay as they were; only the RPC changes verdicts.
  v := coalesce(old.content -> 'validation', public.pending_validation());
  new.content := jsonb_set(new.content, '{validation}', v);
  new.content := new.content || jsonb_build_object('createdAt', coalesce(old.content ->> 'createdAt', ''));
  if new.content is distinct from old.content or new.level_id is distinct from old.level_id
     or new.difficulty is distinct from old.difficulty or new.category is distinct from old.category then
    new.content := new.content || jsonb_build_object('updatedAt', today);
  end if;

  changed := exists (
    select 1 from unnest(array['message', 'choices', 'correctChoice', 'isScam', 'explanation', 'feedback',
                               'sender', 'subject', 'link', 'scenarioContext']) f
     where (new.content -> f) is distinct from (old.content -> f));
  if changed then
    foreach t in array array['teacher', 'expert'] loop
      if public.validation_status(v, t) <> 'Pending' then
        rec := v -> t;
        new.content := jsonb_set(new.content, array['validation', t], public.pending_validation() -> t ||
          jsonb_build_object('comments', format('Reset to Pending on %s: the wording changed after this review. Previous verdict: %s by %s.',
                                                today, public.validation_status(v, t), coalesce(nullif(rec ->> 'reviewer', ''), 'a reviewer'))));
        insert into public.question_validation_events (question_id, track, status, comments, previous)
        values (new.question_id, t, 'Pending', 'Reset: the wording changed after this review.', rec);
      end if;
    end loop;
  end if;
  return new;
end $$;
drop trigger if exists question_bank_guard_validation on public.question_bank;
create trigger question_bank_guard_validation before insert or update on public.question_bank
  for each row execute function public.question_bank_guard_validation();

-- ---------- Recording a verdict ----------
-- p_track 'teacher' or 'expert'; p_status one of the four values (Needs Revision and Rejected need a comment).
-- Teachers (not admins) may only set the teacher track, and always in their own name.
-- Admins record paper forms: p_reviewer (required), p_role, p_date (YYYY-MM-DD or ''), p_ratings, p_document.
create or replace function public.set_question_validation(p_question text, p_track text, p_status text, p_comments text,
                                                          p_reviewer text default null, p_role text default null,
                                                          p_date text default null, p_ratings text default null,
                                                          p_document text default null)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
  uid      uuid := auth.uid();
  admin    boolean := public.is_content_admin();
  teacher  boolean;
  q        public.question_bank;
  old_rec  jsonb;
  name     text;
  rec      jsonb;
begin
  if uid is null or coalesce((auth.jwt() ->> 'is_anonymous')::boolean, false) then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  teacher := public.is_teacher();
  if p_track not in ('teacher', 'expert') then return jsonb_build_object('ok', false, 'error', 'The track must be teacher or expert.'); end if;
  if p_status not in ('Pending', 'Approved', 'Needs Revision', 'Rejected') then
    return jsonb_build_object('ok', false, 'error', 'The status must be Pending, Approved, Needs Revision or Rejected.');
  end if;
  if p_track = 'expert' and not admin then
    raise exception 'Only the content admin records expert verdicts.' using errcode = '42501';
  end if;
  if p_track = 'teacher' and not (admin or teacher) then
    raise exception 'Only teachers and the content admin record teacher verdicts.' using errcode = '42501';
  end if;
  if p_status in ('Needs Revision', 'Rejected') and char_length(btrim(coalesce(p_comments, ''))) < 3 then
    return jsonb_build_object('ok', false, 'error', 'Add a comment that says what should change.');
  end if;
  if char_length(coalesce(p_comments, '')) > 2000 then return jsonb_build_object('ok', false, 'error', 'The comment is too long (2000 characters at most).'); end if;
  if coalesce(p_date, '') <> '' and p_date !~ '^\d{4}-\d{2}-\d{2}$' then
    return jsonb_build_object('ok', false, 'error', 'Write the date as YYYY-MM-DD, or leave it empty.');
  end if;

  select * into q from public.question_bank where question_id = p_question for update;
  if not found then return jsonb_build_object('ok', false, 'error', format('Question %s does not exist.', p_question)); end if;
  old_rec := q.content #> array['validation', p_track];

  if admin then
    name := btrim(coalesce(p_reviewer, ''));
    if p_status <> 'Pending' and name = '' then return jsonb_build_object('ok', false, 'error', 'Write the reviewer''s name as it appears on the signed form.'); end if;
    rec := jsonb_build_object('status', p_status, 'reviewer', name, 'role', btrim(coalesce(p_role, '')),
                              'reviewerUserId', case when p_track = 'teacher' and name = '' then uid::text else '' end,
                              'date', coalesce(nullif(p_date, ''), to_char(now() at time zone 'Asia/Manila', 'YYYY-MM-DD')),
                              'comments', btrim(coalesce(p_comments, '')), 'ratings', btrim(coalesce(p_ratings, '')),
                              'document', btrim(coalesce(p_document, '')));
  else
    select coalesce(nullif(btrim(p.display_name), ''), 'Teacher') into name from public.profiles p where p.id = uid;
    rec := jsonb_build_object('status', p_status, 'reviewer', coalesce(name, 'Teacher'), 'role', 'Teacher',
                              'reviewerUserId', uid::text, 'date', to_char(now() at time zone 'Asia/Manila', 'YYYY-MM-DD'),
                              'comments', btrim(coalesce(p_comments, '')), 'ratings', '', 'document', 'Recorded in the Scam Sense teacher panel');
  end if;
  if p_status = 'Pending' then rec := public.pending_validation() -> p_track || jsonb_build_object('comments', btrim(coalesce(p_comments, ''))); end if;

  perform set_config('scamsense.validation_write', 'on', true);
  update public.question_bank
     set content = jsonb_set(jsonb_set(coalesce(content, '{}'::jsonb), '{validation}', coalesce(content -> 'validation', public.pending_validation())),
                             array['validation', p_track], rec)
                   || jsonb_build_object('updatedAt', to_char(now() at time zone 'Asia/Manila', 'YYYY-MM-DD'))
   where question_id = p_question;
  perform set_config('scamsense.validation_write', '', true);

  insert into public.question_validation_events (question_id, track, status, reviewer, role, comments, previous)
  values (p_question, p_track, p_status, rec ->> 'reviewer', rec ->> 'role', rec ->> 'comments', old_rec);
  return jsonb_build_object('ok', true, 'status', p_status);
end $$;

-- Editors: the verdict history of one question (newest first).
create or replace function public.question_validation_history(p_question text) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
  if not public.can_edit_content() then raise exception 'Only teachers and the content admin can read this.' using errcode = '42501'; end if;
  return coalesce((select jsonb_agg(jsonb_build_object('track', e.track, 'status', e.status, 'reviewer', e.reviewer, 'role', e.role,
                                                      'comments', e.comments, 'decided_at', e.decided_at) order by e.decided_at desc)
                     from public.question_validation_events e where e.question_id = p_question), '[]'::jsonb);
end $$;

-- ---------- What the game downloads ----------
-- Players: active, assigned AND playable questions. Editors: everything (to review and fix).
create or replace function public.get_content_bundle() returns jsonb
language sql stable security definer set search_path = '' as $$
  with editor as (select public.can_edit_content() as yes),
  qs as (
    select q.* from public.question_bank q, editor
     where editor.yes or (q.is_active and q.level_id is not null and public.question_playable(q.content))
  )
  select jsonb_build_object(
    'schemaVersion', 2,
    'contentVersion', coalesce(to_char(greatest((select max(updated_at) from public.question_bank),
                                                (select max(updated_at) from public.content_levels)) at time zone 'UTC',
                                       'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'), ''),
    'source', 'supabase',
    'playRule', 'EitherApproved',
    'categories', coalesce((select jsonb_agg(c.name order by c.sort_order, c.name) from public.content_categories c), '[]'::jsonb),
    'levels', coalesce((select jsonb_agg(l.content || jsonb_build_object('levelId', l.level_id) order by l.level_id)
                          from public.content_levels l), '[]'::jsonb),
    'questions', coalesce((select jsonb_agg(q.content || jsonb_build_object(
                             'questionId', q.question_id, 'levelId', coalesce(q.level_id, ''), 'order', q.sort_order,
                             'isActive', q.is_active, 'category', q.category, 'difficulty', q.difficulty,
                             'questionType', q.question_type, 'messageType', q.message_type)
                           order by q.level_id nulls last, q.sort_order, q.question_id) from qs q), '[]'::jsonb)
  );
$$;

-- ---------- Catalog: one attempt asks the level's draw ----------
-- Same count as LevelContentResolver.PlayedQuestions: per difficulty, the smaller of the draw and the number of
-- playable questions (twins sharing a conceptGroup count once). No draw = every playable question.
create or replace function public.level_question_count(p_level text, p_content jsonb) returns integer
language sql stable security definer set search_path = '' as $$
  with pool as (
    select q.difficulty, count(distinct coalesce(nullif(q.content ->> 'conceptGroup', ''), q.question_id)) as n
      from public.question_bank q
     where q.is_active and q.level_id = p_level and public.question_playable(q.content)
     group by q.difficulty
  ),
  draw as (
    select coalesce((p_content #>> '{draw,easy}')::integer, 0) as e, coalesce((p_content #>> '{draw,medium}')::integer, 0) as m,
           coalesce((p_content #>> '{draw,hard}')::integer, 0) as h
  )
  select case when d.e + d.m + d.h > 0 then
              least(d.e, coalesce((select n from pool where difficulty = 'Easy'), 0))
            + least(d.m, coalesce((select n from pool where difficulty = 'Medium'), 0))
            + least(d.h, coalesce((select n from pool where difficulty = 'Hard'), 0))
         else coalesce((select sum(n) from pool), 0)::integer end
    from draw d;
$$;

create or replace function public.refresh_content_catalog() returns trigger
language plpgsql security definer set search_path = '' as $$
declare
  lv record;
  n integer; k1 integer; k2 integer; slow integer; one integer; two integer;
begin
  insert into public.questions (id, level_id, course, topic, learning_objective)
  select q.question_id, q.level_id,
         coalesce(nullif(btrim(split_part(q.content ->> 'curriculumRef', ' — ', 1)), ''), 'Scam Sense'),
         coalesce(case when strpos(q.content ->> 'curriculumRef', ' — ') > 0
                       then nullif(btrim(substr(q.content ->> 'curriculumRef', strpos(q.content ->> 'curriculumRef', ' — ') + 3)), '') end,
                  nullif(q.category, ''), 'General'),
         coalesce(nullif(q.content ->> 'learningObjective', ''), '-')
    from public.question_bank q
   where q.is_active and q.level_id is not null
  on conflict (id) do update set level_id = excluded.level_id, course = excluded.course, topic = excluded.topic,
                                 learning_objective = excluded.learning_objective;

  for lv in select * from public.content_levels loop
    n := public.level_question_count(lv.level_id, lv.content);
    if n = 0 then continue; end if;   -- the game falls back to its built-in questions; leave the catalog as it was
    k2 := least(greatest(ceil(n * 0.6)::integer, 1), greatest(1, n - 1));
    k1 := least(greatest(n / 2, 1), k2);
    slow := least(lv.base_points, greatest(0, lv.min_correct_points));
    one := greatest(1, k1 * slow - (n - k1) * lv.wrong_penalty);
    two := greatest(one, k2 * slow - (n - k2) * lv.wrong_penalty);
    update public.activities a
       set question_count = n, max_score = n * lv.points_per_question, pass_score = two
     where a.level_id = lv.level_id
       and (a.question_count, a.max_score, a.pass_score) is distinct from (n, n * lv.points_per_question, two);
  end loop;
  return null;
end $$;

-- ---------- Privileges ----------
revoke execute on function public.validation_status(jsonb, text)            from public, anon;
revoke execute on function public.question_playable(jsonb)                  from public, anon;
revoke execute on function public.pending_validation()                      from public, anon;
revoke execute on function public.question_bank_guard_validation()          from public, anon, authenticated;
revoke execute on function public.level_question_count(text, jsonb)         from public, anon, authenticated;
revoke execute on function public.refresh_content_catalog()                 from public, anon, authenticated;
revoke execute on function public.set_question_validation(text, text, text, text, text, text, text, text, text) from public, anon;
revoke execute on function public.question_validation_history(text)         from public, anon;
grant execute on function public.validation_status(jsonb, text), public.question_playable(jsonb), public.pending_validation(),
                          public.set_question_validation(text, text, text, text, text, text, text, text, text),
                          public.question_validation_history(text) to authenticated;
