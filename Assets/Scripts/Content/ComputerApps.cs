/// <summary>The apps on a room's computer.</summary>
public enum ComputerApp { None, Email, Chat, Web }

/// <summary>Which computer app a message belongs to.</summary>
public static class ComputerApps
{
    public static readonly ComputerApp[] All = { ComputerApp.Email, ComputerApp.Chat, ComputerApp.Web };

    /// <summary>
    /// Emails and captured web pages, plus case questions about an email, a chat or something online
    /// (<see cref="QuestionScenes"/>). None = not something you'd open in an app (a phone call, Wi-Fi, a case file).
    /// </summary>
    public static ComputerApp For(ScamMessage m)
    {
        if (m == null) return ComputerApp.None;
        if (m.channel == MessageChannel.Email) return ComputerApp.Email;
        if (m.channel == MessageChannel.Website) return ComputerApp.Web;
        if (m.channel != MessageChannel.Question || !m.HasChoices || m.HasActivity) return ComputerApp.None;
        var scene = QuestionScenes.For(m);
        if (scene.phone) return ComputerApp.None;
        if (!QuestionScenes.TrySplit(m.body, scene.quote, out _)) return ComputerApp.None;
        switch (scene.Kind)
        {
            case ActivityKind.Email: return ComputerApp.Email;
            case ActivityKind.Chat: return ComputerApp.Chat;
            case ActivityKind.Browser:
            case ActivityKind.Form:
            case ActivityKind.Social: return ComputerApp.Web;
            default: return ComputerApp.None;
        }
    }

    /// <summary>One item of the app: "email", "chat", "web page".</summary>
    public static string Item(ComputerApp a) => a == ComputerApp.Chat ? "chat" : a == ComputerApp.Web ? "web page" : "email";
}
