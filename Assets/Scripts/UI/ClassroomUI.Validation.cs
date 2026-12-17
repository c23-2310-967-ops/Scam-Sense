using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using V = QuestionValidationRules;

/// <summary>
/// QUESTIONS tab, validation part: filters (difficulty, teacher status, expert status), the PENDING / APPROVED /
/// NEEDS WORK views, the row chips, and the two separate verdict blocks in the question form.
///   Teacher validation and expert validation are two processes: recording one never changes the other.
///   Teachers record their OWN teacher verdict (the server fills in their name); the expert block is read-only to them.
///   The admin records either verdict from a signed paper form (reviewer name, role, date, ratings, document).
///   Students only get questions that pass the play rule (QuestionValidationRules.MeetsRule).
/// Server side: supabase/migrations/20261206120000_question_validation.sql (set_question_validation).
/// </summary>
public partial class ClassroomUI
{
    string vDiff = "", vTeacher = "", vExpert = "", vView = "";   // "" = any
    string vTrack;                                               // the verdict being recorded: "teacher", "expert" or null
    string vStatus = V.Approved, vComments = "", vReviewer = "", vRole = "", vDate = "", vRatings = "", vDocument = "";
    List<QuestionBankService.ValidationEvent> vHistory;          // the open question's verdict history (null = not loaded)

    string PlayRule => V.Rule(qbank?.data);

    // ---------- Filters ----------

    bool PassesValidationFilters(QuestionRecord q)
    {
        if (vDiff != "" && !string.Equals(q.difficulty, vDiff, StringComparison.OrdinalIgnoreCase)) return false;
        if (vTeacher != "" && V.TeacherStatus(q) != vTeacher) return false;
        if (vExpert != "" && V.ExpertStatus(q) != vExpert) return false;
        switch (vView)
        {
            case "approved": return V.MeetsRule(q, PlayRule);
            case "needswork": return HasObjection(q);
            case "pending": return !V.MeetsRule(q, PlayRule) && !HasObjection(q);
        }
        return true;
    }

    static bool HasObjection(QuestionRecord q)
    {
        string t = V.TeacherStatus(q), x = V.ExpertStatus(q);
        return t == V.NeedsRevision || t == V.Rejected || x == V.NeedsRevision || x == V.Rejected;
    }

    void ValidationFilters(Transform head)
    {
        var views = RowH(head, 52, 8);
        Label(views, "SHOW", 120, Small, Muted, true);
        VFilter(views, "ALL", vView == "", () => vView = "", "View_all");
        VFilter(views, "PENDING", vView == "pending", () => vView = "pending", "View_pending");
        VFilter(views, "APPROVED (PLAYABLE)", vView == "approved", () => vView = "approved", "View_approved");
        VFilter(views, "REJECTED / NEEDS REVISION", vView == "needswork", () => vView = "needswork", "View_needswork");

        var diff = RowH(head, 52, 8);
        Label(diff, "DIFFICULTY", 120, Small, Muted, true);
        foreach (var d in new[] { "", "Easy", "Medium", "Hard" })
        {
            string value = d;
            VFilter(diff, d == "" ? "ANY" : d.ToUpperInvariant(), vDiff == d, () => vDiff = value, "Diff_" + (d == "" ? "any" : d));
        }

        StatusFilterRow(head, "TEACHER", vTeacher, s => vTeacher = s, "Teacher");
        StatusFilterRow(head, "EXPERT", vExpert, s => vExpert = s, "Expert");

        var all = qbank.data.questions.Where(q => q != null).ToList();
        int playable = all.Count(q => q.isActive && !string.IsNullOrEmpty(q.levelId) && V.MeetsRule(q, PlayRule));
        Line(head, $"Play rule: {(PlayRule == V.BothApproved ? "teacher AND expert must approve" : "approved by the teacher OR the expert, and not rejected or sent back by either")}.   " +
                   $"{playable} question{(playable == 1 ? "" : "s")} in levels can be played now.   " +
                   $"Teacher: {Count(all, V.TeacherStatus)}.   Expert: {Count(all, V.ExpertStatus)}.", Small, UIKit.TextSecondary).name = "ValidationSummary";
    }

    static string Count(List<QuestionRecord> qs, Func<QuestionRecord, string> status) =>
        string.Join(", ", V.Statuses.Select(s => $"{qs.Count(q => status(q) == s)} {s.ToLowerInvariant()}"));

    void StatusFilterRow(Transform head, string label, string current, Action<string> set, string name)
    {
        var row = RowH(head, 52, 8);
        Label(row, label, 120, Small, Muted, true);
        VFilter(row, "ANY", current == "", () => set(""), name + "_any");
        foreach (var s in V.Statuses)
        {
            string value = s;
            VFilter(row, s.ToUpperInvariant(), current == s, () => set(value), name + "_" + s.Replace(" ", ""));
        }
    }

    void VFilter(Transform parent, string label, bool on, Action set, string name)
    {
        Btn(parent, label, () => { set(); RenderKeepScroll(); }, on ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary,
            Mathf.Max(90f, 40f + label.Length * 14f), 48, 17).name = "VFilter_" + name;
    }

    // ---------- Row chips ----------

    static string StatusChip(string status)
    {
        string c = status == V.Approved ? UIKit.HexSafe : status == V.Pending ? UIKit.HexAccent : status == V.NeedsRevision ? UIKit.HexWarning : Hex(UIKit.Danger);
        return $"<color={c}>{status}</color>";
    }

    string PlayChip(QuestionRecord q)
    {
        if (!q.isActive) return $"<color={UIKit.HexWarning}>No: off</color>";
        if (string.IsNullOrEmpty(q.levelId)) return $"<color={UIKit.HexWarning}>No: reserve</color>";
        string why = V.BlockReason(q, PlayRule);
        return why == "" ? $"<color={UIKit.HexSafe}>Yes</color>" : $"<color={UIKit.HexWarning}>No: {why}</color>";
    }

    // ---------- Form: the two verdict blocks ----------

    void ValidationSection(Transform card, QuestionRecord q)
    {
        Section(card, "VALIDATION");
        Line(card, $"Created {DateOr(q.createdAt)}   ·   last updated {DateOr(q.updatedAt)}" +
                   (string.IsNullOrEmpty(q.sourceRef) ? "" : $"   ·   source {Esc(q.sourceSet)} {Esc(q.sourceRef)}"), Small, Muted).name = "QuestionDates";
        if (draftIsNew)
        {
            Line(card, "A new question starts Pending for both the teacher and the expert. Students don't get it until it is approved.", Small, Muted);
            return;
        }
        Line(card, $"Plays for students: {PlayChip(q)}.\nTeacher and expert verdicts are separate: recording one never changes the other. " +
                   "Changing the wording sends both back to Pending.", Small, UIKit.TextSecondary).name = "PlayableNote";
        var saved = qbank.data.questions.FirstOrDefault(x => x != null && x.questionId == q.questionId) ?? q;
        VerdictBlock(card, saved, "teacher", "TEACHER VALIDATION", saved.validation?.teacher, true);
        VerdictBlock(card, saved, "expert", "EXPERT VALIDATION", saved.validation?.expert, qAdmin);

        var row = RowH(card, 56);
        Btn(row, vHistory == null ? "SHOW ALL FEEDBACK" : "HIDE FEEDBACK", ToggleValidationHistory, UIKit.HudVariant.Secondary, 330, 52, 18).name = "ValidationHistory";
        if (vHistory != null)
        {
            if (vHistory.Count == 0) Line(card, "No verdicts recorded in the portal yet. Verdicts from paper forms are shown above.", Small, Muted);
            foreach (var e in vHistory)
                Line(card, $"<b>{QuestionDate(e.decided_at)}</b>  ·  {(e.track == "expert" ? "Expert" : "Teacher")}  ·  {StatusChip(V.StatusOf(new ValidationRecord { status = e.status }))}" +
                           $"  ·  {Esc(string.IsNullOrEmpty(e.reviewer) ? "-" : e.reviewer)}{(string.IsNullOrEmpty(e.comments) ? "" : "  ·  “" + Esc(e.comments) + "”")}",
                     Small, UIKit.TextSecondary).name = "ValidationEvent";
        }
    }

    static string DateOr(string d) => string.IsNullOrEmpty(d) ? "(not recorded)" : d;
    static string QuestionDate(string iso) => string.IsNullOrEmpty(iso) || iso.Length < 10 ? iso ?? "" : iso.Substring(0, 10);

    void VerdictBlock(Transform card, QuestionRecord q, string track, string title, ValidationRecord r, bool mayEdit)
    {
        r = r ?? new ValidationRecord();
        string status = V.StatusOf(r);
        var head = Line(card, $"<b>{title}</b>   {StatusChip(status)}", Body, UIKit.TextPrimary);
        head.name = "Verdict_" + track;
        if (status == V.Pending && string.IsNullOrEmpty(r.reviewer))
            Line(card, string.IsNullOrEmpty(r.comments) ? "No verdict recorded yet." : Esc(r.comments), Small, Muted);
        else
        {
            Line(card, $"Reviewer: {Esc(Or(r.reviewer))}{(string.IsNullOrEmpty(r.role) ? "" : "  ·  " + Esc(r.role))}   ·   Date: {Esc(string.IsNullOrEmpty(r.date) ? "not written on the form" : r.date)}", Small, UIKit.TextSecondary);
            if (!string.IsNullOrEmpty(r.comments)) Line(card, $"Comments: “{Esc(r.comments)}”", Small, UIKit.TextSecondary).name = "Comments_" + track;
            if (!string.IsNullOrEmpty(r.ratings)) Line(card, $"Ratings: {Esc(r.ratings)}", Small, Muted);
            if (!string.IsNullOrEmpty(r.document)) Line(card, $"Record: {Esc(r.document)}", Small, Muted);
        }
        if (!mayEdit)
        {
            Line(card, "Only the content admin records the expert's verdict (from the signed validation form).", Small, Muted);
            return;
        }

        if (vTrack != track)
        {
            Btn(card, track == "teacher" ? (qAdmin ? "RECORD TEACHER VERDICT" : "GIVE MY VERDICT") : "RECORD EXPERT VERDICT",
                () => OpenVerdict(track), UIKit.HudVariant.Secondary, 420, 52, 18).name = "OpenVerdict_" + track;
            return;
        }

        var pick = RowH(card, 56, 8);
        Label(pick, "VERDICT", QLabel, Small, Muted, true);
        foreach (var s in V.Statuses)
        {
            string value = s;
            var variant = vStatus != s ? UIKit.HudVariant.Secondary : s == V.Approved ? UIKit.HudVariant.Safe : s == V.Pending ? UIKit.HudVariant.Primary : UIKit.HudVariant.Danger;
            Btn(pick, s.ToUpperInvariant(), () => { vStatus = value; RenderKeepScroll(); }, variant, 60 + s.Length * 15, 52, 17).name = "Verdict_" + s.Replace(" ", "");
        }
        TextRow(card, "COMMENTS", vComments, true, s => vComments = s,
                vStatus == V.NeedsRevision || vStatus == V.Rejected ? "required: what should change" : "optional");
        if (qAdmin)
        {
            TextRow(card, "REVIEWER", vReviewer, false, s => vReviewer = s, "name as signed on the form (required)");
            TextRow(card, "ROLE", vRole, false, s => vRole = s, "e.g. Assistant Dean, IT Head");
            TextRow(card, "DATE", vDate, false, s => vDate = s, "YYYY-MM-DD as written on the form (empty = today)");
            TextRow(card, "RATINGS", vRatings, false, s => vRatings = s, "optional, e.g. all five criteria rated 4");
            TextRow(card, "DOCUMENT", vDocument, false, s => vDocument = s, "optional: which form or file holds the signature");
        }
        else Line(card, "Recorded in your name with today's date.", Small, Muted);

        var actions = RowH(card, 60);
        Btn(actions, qSaving ? "SAVING…" : "RECORD VERDICT", () => RecordVerdict(q.questionId, track), UIKit.HudVariant.Primary, 300).name = "RecordVerdict";
        Btn(actions, "CANCEL", () => { vTrack = null; RenderKeepScroll(); }, UIKit.HudVariant.Secondary, 200).name = "CancelVerdict";
    }

    static string Or(string s) => string.IsNullOrEmpty(s) ? "-" : s;

    void OpenVerdict(string track)
    {
        vTrack = track;
        vStatus = V.Approved; vComments = ""; vReviewer = ""; vRole = ""; vDate = ""; vRatings = ""; vDocument = "";
        RenderKeepScroll();
    }

    async void RecordVerdict(string questionId, string track)
    {
        if (qSaving) return;
        if ((vStatus == V.NeedsRevision || vStatus == V.Rejected) && (vComments ?? "").Trim().Length < 3)
        { SetStatus("Add a comment that says what should change.", true); return; }
        if (qAdmin && vStatus != V.Pending && (vReviewer ?? "").Trim().Length == 0)
        { SetStatus("Write the reviewer's name as it appears on the signed form.", true); return; }
        int v = version;
        qSaving = true;
        RenderKeepScroll();
        try
        {
            var res = qAdmin
                ? await QuestionBankService.SetValidationAsync(questionId, track, vStatus, vComments, vReviewer.Trim(), vRole.Trim(), vDate.Trim(), vRatings.Trim(), vDocument.Trim())
                : await QuestionBankService.SetValidationAsync(questionId, track, vStatus, vComments);
            if (!Current(v)) return;
            if (!res.ok) { SetStatus(res.error, true); return; }
            string msg = $"{questionId}: {(track == "expert" ? "expert" : "teacher")} verdict recorded as {vStatus}.";
            vTrack = null; vHistory = null;
            LoadQuestionBank(() =>
            {
                var fresh = qbank.data.questions.FirstOrDefault(x => x != null && x.questionId == questionId);
                if (draft != null && fresh != null && draft.questionId == questionId)
                {
                    draft.validation = QuestionEditing.Copy(fresh).validation;   // keep the form's unsaved text edits
                    draft.updatedAt = fresh.updatedAt;
                }
                SetStatus(msg + (fresh != null ? $" Plays for students: {UIKit.StripRichText(PlayChip(fresh))}." : ""), false);
            });
        }
        catch (Exception e) { if (Current(v)) SetStatus(QuestionBankService.Message(e), true); }
        finally { qSaving = false; if (Current(v) && draft != null) RenderKeepScroll(); }
    }

    async void ToggleValidationHistory()
    {
        if (vHistory != null) { vHistory = null; RenderKeepScroll(); return; }
        if (draft == null) return;
        int v = version;
        string id = draft.questionId;
        try
        {
            var h = await QuestionBankService.ValidationHistoryAsync(id);
            if (!Current(v) || draft == null || draft.questionId != id) return;
            vHistory = h;
            RenderKeepScroll();
        }
        catch (Exception e) { if (Current(v)) SetStatus(QuestionBankService.Message(e), true); }
    }
}
