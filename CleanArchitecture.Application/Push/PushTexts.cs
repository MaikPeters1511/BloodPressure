namespace CleanArchitecture.Application.Push;

/// <summary>
/// Der einzige Text, der auf dem Sperrbildschirm erscheint: ohne Art des Hinweises, Kategorie oder Werte (ADR 0009).
/// </summary>
public static class PushTexts
{
    public static PushMessage For(string culture)
    {
        var text = culture == "en" ? "New notice in the app" : "Neuer Hinweis in der App";
        return new PushMessage(text, text);
    }
}
