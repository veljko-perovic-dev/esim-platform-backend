namespace Project.Domain.Events.Payments;

/// <summary>
/// The same event for every payment gateway. From here on, nobody knows whether the money came through Stripe or Mollie.
/// </summary>
public class PaymentSucceededEvent
{
    public required string Gateway { get; init; }
    public required string PaymentId { get; init; }
    public required string EventType { get; init; }

    // What was paid for: "order", "topup" or "future_order".
    public string? Purpose { get; init; }

    // Written when the payment is created, and returned by the gateway together with the payment.
    public string MetadataJson { get; init; } = "{}";
}
