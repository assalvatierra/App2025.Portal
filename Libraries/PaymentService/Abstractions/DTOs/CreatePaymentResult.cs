namespace PaymentService.Abstractions.DTOs;

public class CreatePaymentResult
{
    public bool Success { get; set; }

    public string ProviderReference { get; set; } = string.Empty;

    public string CheckoutUrl { get; set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; set; }

    public string? ErrorMessage { get; set; }
}
