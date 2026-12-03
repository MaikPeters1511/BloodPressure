namespace CleanArchitecture.Infrastructure.Insights;

/// <summary>
/// Gesundheitsdaten sollen den Rechner nicht unbemerkt verlassen (Epic 11): In Produktion darf <c>Llm:Endpoint</c> nur auf
/// den eigenen Rechner zeigen, es sei denn, <c>Llm:AllowRemote=true</c> erlaubt es ausdrücklich.
/// </summary>
public static class LlmEndpointPolicy
{
    public static void Validate(string? endpoint, bool allowRemote, bool isProduction)
    {
        if (!isProduction || allowRemote || string.IsNullOrWhiteSpace(endpoint))
        {
            return;
        }

        // IsLoopback gilt für localhost, 127.0.0.0/8 und ::1.
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || !uri.IsLoopback)
        {
            throw new InvalidOperationException(
                "Llm__Endpoint zeigt nicht auf diesen Rechner. Dabei würden Gesundheitsdaten ihn verlassen; "
                + "wenn das gewollt ist, Llm__AllowRemote=true setzen (siehe docs/betrieb-persoenliche-tipps.md).");
        }
    }
}
