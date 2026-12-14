using System.Collections.Concurrent;
using CleanArchitecture.Application.Push;

namespace CleanArchitecture.Tests;

/// <summary>Merkt sich die Sendungen; das Ergebnis bestimmt der Test.</summary>
public sealed class FakePushSender : IPushSender
{
    public ConcurrentQueue<(PushTarget Target, PushMessage Message)> Sent { get; } = new();

    public Func<PushTarget, PushSendResult> Result { get; set; } = _ => PushSendResult.Accepted;

    public TimeSpan Duration { get; set; } = TimeSpan.Zero;

    public async Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken cancellationToken = default)
    {
        Sent.Enqueue((target, message));
        await Task.Delay(Duration, cancellationToken);
        return Result(target);
    }
}
