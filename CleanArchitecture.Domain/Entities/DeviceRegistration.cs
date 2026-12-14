namespace CleanArchitecture.Domain.Entities;

public enum DevicePlatform
{
    Ios,
    Android,
    Web
}

/// <summary>Gerät oder Browser, das Push-Hinweise eines Nutzers empfängt. <c>Id</c> ist die Kennung der Installation.</summary>
public class DeviceRegistration
{
    /// <summary>Höchstzahl je Nutzer; eine weitere ersetzt die am längsten nicht erneuerte.</summary>
    public const int MaxPerUser = 5;

    public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public DevicePlatform Platform { get; set; }

    /// <summary>Geräte-Token (iOS, Android) bzw. Subscription-Endpunkt (Web). Nie loggen oder ausgeben.</summary>
    public string Token { get; set; } = "";
    public string? P256dh { get; set; }
    public string? Auth { get; set; }
    public string Culture { get; set; } = "de";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
