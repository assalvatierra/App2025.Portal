namespace PaymentService.Abstractions.DTOs;

public class RefundPaymentRequest
{
    public string ProviderPaymentReference { get; set; } = string.Empty;

    public decimal? Amount { get; set; }

    public string? Reason { get; set; }
}
