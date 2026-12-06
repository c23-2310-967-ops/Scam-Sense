-- ONE-TIME LIVE CLEAN-UP (2026-12-06): deletes the 30 curriculum questions E01-E10, M01-M10 and H01-H10 from
-- public.question_bank. They have no validation record, and the user asked for them to be removed from the game.
--
-- What is kept:
--   * question_bank_history: the delete trigger stores each deleted row in full (restorable).
--   * public.questions (classroom catalog) and every student result: untouched, so old reports still show
--     these questions' topics. submit_game_result() never accepts them again, because no level asks them.
-- The local bank file keeps them turned off (Pending), so they can return if a signed validation form turns up.
-- Run in the Supabase SQL editor. Safe to run twice.

begin;

delete from public.question_bank
 where question_id ~ '^(E|M|H)(0[1-9]|10)$';

-- Shows what is left (expect 0 rows).
select question_id from public.question_bank where question_id ~ '^(E|M|H)(0[1-9]|10)$';

commit;
