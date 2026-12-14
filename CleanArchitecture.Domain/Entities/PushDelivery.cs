namespace CleanArchitecture.Domain.Entities;

public enum PushDeliveryStatus
{
    Pending,
    Sent,
    Failed
}

/// <summary>Zustellauftrag eines kritischen Hinweises an ein Gerät (Outbox, ADR 0009).</summary>
public class PushDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NotificationId { get; set; }
    public Guid DeviceRegistrationId { get; set; }
    public DeviceRegistration? Device { get; set; }
    public PushDeliveryStatus Status { get; set; } = PushDeliveryStatus.Pending;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }

    /// <summary>Fehlerkennung des letzten Versuchs, ohne Token oder Nachrichtentext.</summary>
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
