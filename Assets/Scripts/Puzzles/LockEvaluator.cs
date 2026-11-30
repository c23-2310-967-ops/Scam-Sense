using System.Text;
using System.Text.RegularExpressions;

/// <summary>Checks lock input against the expected value, and fills clue-text tokens. Pure functions (unit-tested).</summary>
public static class LockEvaluator
{
    /// <summary>Digits: spaces and dashes ignored. Password: trimmed, case-insensitive unless asked.</summary>
    public static bool CheckCode(string expected, string input)
    {
        if (string.IsNullOrEmpty(expected) || input == null) return false;
        return Normalize(expected) == Normalize(input);

        static string Normalize(string s) => s.Replace(" ", "").Replace("-", "").Trim();
    }

    public static bool CheckPassword(string expected, string input, bool caseSensitive)
    {
        if (string.IsNullOrEmpty(expected) || input == null) return false;
        return string.Compare(expected.Trim(), input.Trim(), !caseSensitive, System.Globalization.CultureInfo.InvariantCulture) == 0;
    }

    public static bool CheckSequence(string[] expected, string[] order)
    {
        if (expected == null || order == null || expected.Length < 2 || expected.Length != order.Length) return false;
        for (int i = 0; i < expected.Length; i++) if (expected[i] != order[i]) return false;
        return true;
    }

    /// <summary>"1st", "2nd", "3rd", "4th"... for fragment labels (index is 0-based).</summary>
    public static string Ordinal(int index)
    {
        int n = index + 1;
        string suffix = (n % 100 >= 11 && n % 100 <= 13) ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n + suffix;
    }

    static readonly Regex Token = new Regex(@"\{secret:([A-Za-z0-9_\-]+)(?::(\d+))?\}", RegexOptions.Compiled);

    /// <summary>
    /// Replaces {secret:id} with the secret's value and {secret:id:2} with its 3rd character.
    /// Unknown secrets or out-of-range indices become "?" so a broken clue is visible, never a crash.
    /// </summary>
    public static string Resolve(string text, System.Func<string, string> secretValue)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf("{secret:", System.StringComparison.Ordinal) < 0) return text ?? "";
        return Token.Replace(text, m =>
        {
            string v = secretValue != null ? secretValue(m.Groups[1].Value) : null;
            if (string.IsNullOrEmpty(v)) return "?";
            if (!m.Groups[2].Success) return v;
            int i = int.Parse(m.Groups[2].Value);
            return i >= 0 && i < v.Length ? v[i].ToString() : "?";
        });
    }

    /// <summary>True if the text contains a token (validator uses this to check references).</summary>
    public static MatchCollection Tokens(string text) => Token.Matches(text ?? "");

    /// <summary>A random value of the given length from the charset (deterministic for a seed).</summary>
    public static string RandomValue(System.Random rng, int length, string charset)
    {
        if (string.IsNullOrEmpty(charset)) charset = "0123456789";
        var sb = new StringBuilder(length);
        for (int i = 0; i < length; i++) sb.Append(charset[rng.Next(charset.Length)]);
        return sb.ToString();
    }
}
