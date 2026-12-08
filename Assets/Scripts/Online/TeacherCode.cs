using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>
/// Teacher access codes: 12 characters from the class-code alphabet (no I, O, 0, 1), shown as XXXX-XXXX-XXXX.
/// An admin generates them in CLASSROOM > TEACHER CODES; each one turns one account into a teacher, once.
/// The server makes, checks and redeems the codes (supabase/migrations/20261204103428_teacher_access_codes.sql:
/// teacher_access_codes.code ~ '^[A-HJ-NP-Z2-9]{12}$'). This class only cleans up and pre-checks what is typed,
/// formats codes for display, and filters the admin's list. ClassroomTests checks it against the migration.
/// </summary>
public static class TeacherCode
{
    public const string Alphabet = ClassCode.Alphabet;
    public const int Length = 12;

    public static readonly string[] Statuses = { "unused", "used", "expired", "revoked" };

    /// <summary>Upper case, spaces / dashes / anything else removed ("abcd-efgh-jkmn" -> "ABCDEFGHJKMN").</summary>
    public static string Normalize(string raw) => ClassCode.Normalize(raw);

    public static bool IsValid(string raw) => Problem(raw) == null;

    /// <summary>Null when the code can be sent, otherwise what is wrong with it (shown under the field).</summary>
    public static string Problem(string raw)
    {
        string code = Normalize(raw);
        if (code.Length == 0) return "Enter the teacher code from your admin.";
        if (code.Length != Length) return "Teacher codes have 12 letters and numbers, like ABCD-EFGH-JKMN.";
        foreach (char c in code)
            if (Alphabet.IndexOf(c) < 0)
                return c == 'O' || c == '0' || c == 'I' || c == '1'
                    ? "Teacher codes never use O, 0, I or 1. Check the code with your admin."
                    : "That isn't a valid teacher code.";
        return null;
    }

    /// <summary>"ABCDEFGHJKMN" -> "ABCD-EFGH-JKMN". Anything else is returned cleaned up but unformatted.</summary>
    public static string Display(string code)
    {
        code = Normalize(code);
        return code.Length == Length ? code.Substring(0, 4) + "-" + code.Substring(4, 4) + "-" + code.Substring(8) : code;
    }

    /// <summary>A random code with the server's rule (tests and editor previews only; the server makes the real ones).</summary>
    public static string Generate(System.Random rng)
    {
        var sb = new StringBuilder(Length);
        for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
        return sb.ToString();
    }

    /// <summary>Status label for the badge: Unused / Used / Expired / Revoked.</summary>
    public static string StatusLabel(string status) =>
        status == "used" ? "Used" : status == "expired" ? "Expired" : status == "revoked" ? "Revoked" : "Unused";

    /// <summary>Which actions the admin table offers. The server enforces the same rules.</summary>
    public static bool CanRevoke(string status) => status == "unused" || status == "expired";
    public static bool CanDelete(string status) => status != "used";

    /// <summary>
    /// The admin table's search and filter: <paramref name="status"/> "" = all; <paramref name="search"/> matches the code
    /// (with or without dashes), the note, the teacher's name or email. Order is kept (the server sends newest first).
    /// </summary>
    public static List<ClassroomModels.TeacherCodeRow> Filter(IEnumerable<ClassroomModels.TeacherCodeRow> rows, string status, string search)
    {
        string s = (search ?? "").Trim();
        string sCode = Normalize(s);
        return (rows ?? Enumerable.Empty<ClassroomModels.TeacherCodeRow>())
            .Where(r => r != null && (string.IsNullOrEmpty(status) || r.status == status))
            .Where(r => s.Length == 0
                        || (sCode.Length > 0 && (r.code ?? "").Contains(sCode))
                        || Has(r.note, s) || Has(r.teacher_name, s) || Has(r.teacher_email, s))
            .ToList();
    }

    /// <summary>How many rows have each status (for the filter buttons).</summary>
    public static Dictionary<string, int> Counts(IEnumerable<ClassroomModels.TeacherCodeRow> rows)
    {
        var d = Statuses.ToDictionary(x => x, x => 0);
        foreach (var r in rows ?? Enumerable.Empty<ClassroomModels.TeacherCodeRow>())
            if (r != null && d.ContainsKey(r.status ?? "")) d[r.status]++;
        return d;
    }

    static bool Has(string field, string s) => !string.IsNullOrEmpty(field) && field.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0;
}
