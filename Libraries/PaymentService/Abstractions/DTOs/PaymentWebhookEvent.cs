using PaymentService.Abstractions.DTOs.Enums;

namespace PaymentService.Abstractions.DTOs;

public class PaymentWebhookEvent
{
    public string ProviderEventId { get; set; } = string.Empty;

    public string ProviderReference { get; set; } = string.Empty;

    public string? ProviderPaymentReference { get; set; }

    public PaymentStatus Status { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }
}
