using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using M = ClassroomModels;

/// <summary>
/// TEACHER CODES tab (admins only) and the teacher sign-up flow (supabase/migrations/20261204103428_teacher_access_codes.sql).
///   Admin:   GENERATE TEACHER CODE makes a single-use code (shown large with COPY); the table lists every code with its
///            status (Unused / Used / Expired / Revoked), the teacher who used it, and COPY / REVOKE / DELETE. Revoke and
///            delete ask for confirmation in a dialog. Filter by status and search by code, note or teacher.
///   Teacher: enters the code while creating (or after signing in to) an account. The server redeems it once, gives the
///            account the Teacher role and links it to the code.
/// Every rule is enforced by the server functions; the buttons shown here are only a convenience.
/// </summary>
public partial class ClassroomUI
{
    List<M.TeacherCodeRow> teacherCodes;
    bool codesLoading, codeBusy;
    string codesError;
    string codeFilter = "";                  // "" = all, or unused / used / expired / revoked
    string codeSearch = "";
    string codeNote = "";
    int codeDays = 30;                       // 0 = never expires
    M.CodeResult lastCode;                   // the code just generated (shown large until the tab is left)
    string confirmCodeId;                    // the dialog: which code...
    bool confirmCodeDelete;                  // ...and revoke (false) or delete (true)
    GameObject codeDialog;

    /// <summary>A code typed on the sign-up card, redeemed as soon as the new account is signed in (see Reload).</summary>
    string pendingTeacherCode;
    TMP_InputField signupCodeField;
    TMP_Text signupCodeError;

    static readonly int[] CodeValidity = { 7, 30, 90, 0 };

    // ---------- Admin: TEACHER CODES ----------

    void TeacherCodesTab()
    {
        if (!portalAdmin)
        {
            UICharts.Empty(UICharts.Card(content, "Teacher codes"), "Only admins can generate teacher codes.");
            return;
        }

        // 1) Generate
        var gen = UICharts.Card(content, "Generate a teacher code",
            "Each code works once. The teacher enters it when creating their account, and that account becomes a teacher. Codes are random and can't be guessed.");
        var noteRow = RowH(gen, 60);
        Label(noteRow, "FOR (OPTIONAL)", 230, Small, Muted, true);
        var note = Input(noteRow, "CodeNoteInput", "who the code is for, e.g. Ms. Santos", 80, 520);
        note.text = codeNote;
        note.onValueChanged.AddListener(s => codeNote = s);
        var daysRow = RowH(gen, 56, 10);
        Label(daysRow, "VALID FOR", 230, Small, Muted, true);
        foreach (int d in CodeValidity)
        {
            int days = d;
            string label = d == 0 ? "NO EXPIRY" : d + " DAYS";
            Btn(daysRow, label, () => { codeDays = days; RenderKeepScroll(); },
                codeDays == d ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary, d == 0 ? 210 : 160, 52, 19).name = "CodeDays_" + d;
        }
        var genRow = RowH(gen, 66);
        Btn(genRow, codeBusy ? "GENERATING…" : "GENERATE TEACHER CODE", GenerateTeacherCode, UIKit.HudVariant.Primary, 480, 64, 24).name = "GenerateTeacherCode";

        // 2) The code just generated
        if (lastCode != null && lastCode.ok)
        {
            var fresh = UICharts.Card(content, "New teacher code");
            var row = RowH(fresh, 84);
            var big = Line(row, $"<color={UIKit.HexAccent}><b>{TeacherCode.Display(lastCode.code)}</b></color>", 46f, UIKit.TextPrimary);
            big.characterSpacing = 6f;
            big.name = "NewTeacherCode";
            Btn(row, "COPY CODE", () => CopyCode(lastCode.code), UIKit.HudVariant.Safe, 260, 62).name = "CopyNewCode";
            Line(fresh, (string.IsNullOrEmpty(lastCode.expires_at) ? "Never expires." : $"Valid until {M.DateTimeText(lastCode.expires_at)}.") +
                        (string.IsNullOrEmpty(lastCode.note) ? "" : $"  For: {Esc(lastCode.note)}.") +
                        "  Give it to the teacher privately: anyone with the code can use it once.", Small, Muted);
        }

        // 3) All codes
        var list = UICharts.Card(content, "Teacher codes", "Used codes stay listed with the teacher who registered with them.");
        if (!string.IsNullOrEmpty(codesError))
        {
            Line(list, Esc(codesError), Body, UIKit.Danger);
            Btn(list, "TRY AGAIN", () => { codesError = null; LoadTeacherCodes(); }, UIKit.HudVariant.Primary, 260);
            ConfirmCodeDialog();
            return;
        }
        if (teacherCodes == null)
        {
            if (!codesLoading) LoadTeacherCodes();
            Line(list, "Loading teacher codes…", Body, Muted);
            return;
        }

        var counts = TeacherCode.Counts(teacherCodes);
        var filters = RowH(list, 52, 10);
        CodeFilterButton(filters, $"ALL ({teacherCodes.Count})", "");
        foreach (var s in TeacherCode.Statuses) CodeFilterButton(filters, $"{TeacherCode.StatusLabel(s).ToUpperInvariant()} ({counts[s]})", s);

        var searchRow = RowH(list, 60);
        var search = Input(searchRow, "CodeSearchInput", "search code, note or teacher", 60, 520);
        search.text = codeSearch;
        search.onSubmit.AddListener(s => { codeSearch = s ?? ""; RenderKeepScroll(); });
        Btn(searchRow, "SEARCH", () => { codeSearch = search.text ?? ""; RenderKeepScroll(); }, UIKit.HudVariant.Secondary, 180, 56, 20).name = "CodeSearch";
        if (codeSearch.Length > 0)
            Btn(searchRow, "CLEAR", () => { codeSearch = ""; RenderKeepScroll(); }, UIKit.HudVariant.Secondary, 160, 56, 20).name = "CodeSearchClear";

        var shown = TeacherCode.Filter(teacherCodes, codeFilter, codeSearch);
        if (shown.Count == 0)
        {
            UICharts.Empty(list, teacherCodes.Count == 0 ? "No teacher codes yet. Generate one above." : "No codes match.");
            ConfirmCodeDialog();
            return;
        }
        var cols = new[] { 250f, 170f, 150f, -1f, 190f, 480f };
        TableRow(list, cols, true, "ACCESS CODE", "GENERATED", "STATUS", "ASSIGNED TEACHER", "EXPIRES", "ACTIONS");
        foreach (var c in shown)
        {
            string teacher = c.status == "used"
                ? Esc(c.teacher_name) + (string.IsNullOrEmpty(c.teacher_email) ? "" : $"  <color=#94A3B8>{Esc(c.teacher_email)}</color>")
                : (string.IsNullOrEmpty(c.note) ? "-" : $"<color=#94A3B8>for {Esc(c.note)}</color>");
            string expires = c.status == "used" ? "used " + M.ShortDate(c.used_at)
                           : c.status == "revoked" ? "revoked " + M.ShortDate(c.revoked_at)
                           : string.IsNullOrEmpty(c.expires_at) ? "never" : M.ShortDate(c.expires_at);
            var row = TableRow(list, cols, false, $"<b>{TeacherCode.Display(c.code)}</b>", M.ShortDate(c.created_at), null, teacher, expires, null);
            row.name = "CodeRow_" + c.code;
            StatusBadge(row.GetChild(2), c.status);

            var cell = (RectTransform)row.GetChild(row.childCount - 1);
            var h = UIKit.Horizontal(cell, 10, TextAnchor.MiddleRight);
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            string id = c.id, code = c.code;
            Btn(cell, "COPY", () => CopyCode(code), UIKit.HudVariant.Secondary, 130, 46, 18).name = "Copy_" + code;
            if (TeacherCode.CanRevoke(c.status))
                Btn(cell, "REVOKE", () => AskCodeAction(id, false), UIKit.HudVariant.Secondary, 150, 46, 18).name = "Revoke_" + code;
            if (TeacherCode.CanDelete(c.status))
                Btn(cell, "DELETE", () => AskCodeAction(id, true), UIKit.HudVariant.Danger, 150, 46, 18).name = "Delete_" + code;
        }
        ConfirmCodeDialog();
    }

    void CodeFilterButton(Transform parent, string label, string status)
    {
        bool on = codeFilter == status;
        Btn(parent, label, () => { if (codeFilter == status) return; codeFilter = status; RenderKeepScroll(); },
            on ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary, Mathf.Max(150f, 40f + label.Length * 14f), 50, 18).name = "CodeFilter_" + (status == "" ? "all" : status);
    }

    /// <summary>Unused green, Used blue, Expired amber, Revoked red: always with the word, never colour alone.</summary>
    static void StatusBadge(Transform cell, string status)
    {
        var h = UIKit.Horizontal((RectTransform)cell, 0, TextAnchor.MiddleLeft);
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        Color c = status == "used" ? UIKit.Accent : status == "expired" ? UIKit.Warning : status == "revoked" ? UIKit.Danger : UIKit.Safe;
        var t = UIKit.Badge(cell, TeacherCode.StatusLabel(status).ToUpperInvariant(), new Color(c.r, c.g, c.b, 0.18f), c, 16f);
        t.transform.parent.name = "Status_" + status;
    }

    void CopyCode(string code)
    {
        GUIUtility.systemCopyBuffer = TeacherCode.Display(code);
        SetStatus($"Copied {TeacherCode.Display(code)} to the clipboard.", false);
    }

    async void LoadTeacherCodes(Action after = null)
    {
        int v = version;
        codesLoading = true;
        try
        {
            teacherCodes = await ClassroomService.TeacherCodesAsync("");
            codesError = null;
        }
        catch (SupabaseException se) when (se.Status == 404 || (se.Code ?? "").Contains("PGRST202"))
        {
            codesError = "Teacher codes aren't set up on the server yet (developer: apply supabase/migrations/20261204103428_teacher_access_codes.sql).";
        }
        catch (Exception e) { codesError = ClassroomService.Message(e); }
        finally { codesLoading = false; }
        if (!Current(v) || tab != Tab.TeacherCodes) return;
        after?.Invoke();
        RenderKeepScroll();
    }

    async void GenerateTeacherCode()
    {
        if (codeBusy) return;
        int v = version;
        codeBusy = true;
        RenderKeepScroll();
        try
        {
            var res = await ClassroomService.GenerateTeacherCodeAsync(codeDays > 0 ? codeDays : (int?)null, codeNote);
            if (!Current(v)) return;
            if (!res.ok) { SetStatus(res.error, true); return; }
            lastCode = res;
            codeNote = "";
            teacherCodes = null;
            LoadTeacherCodes(() => SetStatus($"Teacher code {TeacherCode.Display(res.code)} generated. Copy it and give it to the teacher.", false));
        }
        catch (Exception e) { if (Current(v)) SetStatus(ClassroomService.Message(e), true); }
        finally { codeBusy = false; if (Current(v)) RenderKeepScroll(); }
    }

    void AskCodeAction(string id, bool delete)
    {
        confirmCodeId = id;
        confirmCodeDelete = delete;
        RenderKeepScroll();
    }

    void CancelCodeAction()
    {
        confirmCodeId = null;
        RenderKeepScroll();
    }

    async void ConfirmCodeAction()
    {
        string id = confirmCodeId;
        bool delete = confirmCodeDelete;
        var row = teacherCodes?.FirstOrDefault(c => c.id == id);
        confirmCodeId = null;
        if (id == null || codeBusy) { RenderKeepScroll(); return; }
        int v = version;
        codeBusy = true;
        RenderKeepScroll();
        try
        {
            var res = delete ? await ClassroomService.DeleteTeacherCodeAsync(id) : await ClassroomService.RevokeTeacherCodeAsync(id);
            if (!Current(v)) return;
            if (!res.ok) { SetStatus(res.error, true); return; }
            string shown = row != null ? TeacherCode.Display(row.code) : "The code";
            if (lastCode != null && lastCode.id == id) lastCode = null;
            teacherCodes = null;
            LoadTeacherCodes(() => SetStatus(delete ? $"{shown} deleted." : $"{shown} revoked. It can no longer be used.", false));
        }
        catch (Exception e) { if (Current(v)) SetStatus(ClassroomService.Message(e), true); }
        finally { codeBusy = false; if (Current(v)) RenderKeepScroll(); }
    }

    /// <summary>The confirmation dialog over the whole panel (built after the tab, so it sits on top).</summary>
    void ConfirmCodeDialog()
    {
        if (confirmCodeId == null) return;
        var row = teacherCodes?.FirstOrDefault(c => c.id == confirmCodeId);
        if (row == null) { confirmCodeId = null; return; }

        var dimRect = UIKit.Dimmer(panel, 0.72f);
        dimRect.name = "CodeConfirmDialog";
        codeDialog = dimRect.gameObject;
        var box = UIKit.Rect("Box", dimRect);
        UIKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 0));
        UIKit.PanelImage(box);
        UIKit.AccentStrip(box, confirmCodeDelete ? UIKit.Danger : UIKit.Warning, 6f);
        var v = UIKit.Vertical(box, 36, 18);
        UIKit.FitHeight(box);

        string code = TeacherCode.Display(row.code);
        var title = UIKit.Text(box, "Title", confirmCodeDelete ? "DELETE THIS CODE?" : "REVOKE THIS CODE?", UIKit.SizeH2, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true);
        title.characterSpacing = 4f;
        Line(box, $"<color={UIKit.HexAccent}><b>{code}</b></color>" + (string.IsNullOrEmpty(row.note) ? "" : $"   <color=#94A3B8>for {Esc(row.note)}</color>"), 30f, UIKit.TextPrimary);
        Line(box, confirmCodeDelete
            ? "The code is removed from the list and can never be used. This can't be undone."
            : "Nobody will be able to register with this code. It stays in the list as Revoked. This can't be undone.", Body, UIKit.TextSecondary);
        var buttons = RowH(box, 62);
        Btn(buttons, "CANCEL", CancelCodeAction, UIKit.HudVariant.Secondary, 220).name = "CancelCodeAction";
        Btn(buttons, confirmCodeDelete ? "DELETE CODE" : "REVOKE CODE", ConfirmCodeAction, UIKit.HudVariant.Danger, 280).name = "ConfirmCodeAction";
    }

    void CloseCodeDialog()
    {
        if (codeDialog != null) { codeDialog.SetActive(false); Destroy(codeDialog); }
        codeDialog = null;
    }

    // ---------- Teacher sign-up (signed out or guest) ----------

    /// <summary>"Teacher? Enter your code, then create your account": the code is redeemed as soon as the account is ready.</summary>
    void TeacherSignUpCard(Transform parent, bool guest)
    {
        var card = UICharts.Card(parent, "Teachers: register with your teacher code",
            "Your admin gives you a single-use teacher code. Enter it, then create your account (or sign in to an existing one). " +
            (guest ? "Guest accounts can't be teachers. " : "") + "The code is checked by the server and works only once.");
        var row = RowH(card, 62);
        signupCodeField = Input(row, "SignupTeacherCodeInput", "XXXX-XXXX-XXXX", 20, 360);
        signupCodeField.onSubmit.AddListener(_ => StartTeacherSignUp(true));
        Btn(row, "CREATE TEACHER ACCOUNT", () => StartTeacherSignUp(true), UIKit.HudVariant.Primary, 440, 58, 20).name = "CreateTeacherAccount";
        Btn(row, "SIGN IN", () => StartTeacherSignUp(false), UIKit.HudVariant.Secondary, 200, 58, 20).name = "TeacherSignIn";
        signupCodeError = Line(card, "", Small, UIKit.Danger);
        signupCodeError.gameObject.SetActive(false);
    }

    void StartTeacherSignUp(bool create)
    {
        if (signupCodeField == null) return;
        string problem = TeacherCode.Problem(signupCodeField.text);
        if (problem != null) { ShowFieldError(signupCodeError, problem); return; }
        pendingTeacherCode = TeacherCode.Normalize(signupCodeField.text);
        AccountFlow(create);
    }

    /// <summary>
    /// Called from Reload once the role is known: redeems the code typed on the sign-up card. Returns the role to use.
    /// A code is only ever sent for a signed-in account (never a guest); the server checks everything again.
    /// </summary>
    async System.Threading.Tasks.Task<ClassroomService.Role> RedeemPendingTeacherCodeAsync(ClassroomService.Role role)
    {
        string code = pendingTeacherCode;
        pendingTeacherCode = null;
        if (string.IsNullOrEmpty(code) || role == ClassroomService.Role.Teacher) return role;
        if (svc.CurrentMode != CloudAccountService.Mode.Player)
        {
            pendingCodeMessage = ("Guests can't be teachers. Create an account, then enter your teacher code.", true);
            return role;
        }
        try
        {
            var res = await ClassroomService.ClaimTeacherAsync(code);
            if (res.ok)
            {
                tab = Tab.Classes;
                pendingCodeMessage = ("Teacher account ready. Create your first class to get a class code.", false);
                return ClassroomService.Role.Teacher;
            }
            pendingCodeMessage = ("Your account was created, but the teacher code was refused: " + res.error + " Enter a valid code below.", true);
        }
        catch (Exception e) { pendingCodeMessage = ("Your account is ready, but the teacher code couldn't be checked: " + ClassroomService.Message(e), true); }
        return role;
    }

    (string text, bool error)? pendingCodeMessage;

#if UNITY_EDITOR
    /// <summary>Editor only (layout checks): shows the TEACHER CODES tab with rows passed in instead of the server's.</summary>
    public void EditorPreviewTeacherCodes(List<M.TeacherCodeRow> rows, bool teacher, M.CodeResult fresh = null, string confirmId = null, bool confirmDelete = false)
    {
        version++;
        previewTeacher = true;
        previewAsTeacher = teacher;
        portalAdmin = qAdmin = true;
        classes = classes ?? new List<M.ClassInfo>();
        teacherCodes = rows;
        lastCode = fresh;
        confirmCodeId = confirmId;
        confirmCodeDelete = confirmDelete;
        tab = Tab.TeacherCodes;
        if (!IsOpen) { dim.SetActive(true); panel.gameObject.SetActive(true); IsOpen = true; }
        Render();
    }
#endif
}
