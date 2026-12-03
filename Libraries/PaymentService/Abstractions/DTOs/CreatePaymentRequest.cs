namespace PaymentService.Abstractions.DTOs;

public class CreatePaymentRequest
{
    public string ReservationId { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "PHP";

    public string SuccessUrl { get; set; } = string.Empty;

    public string CancelUrl { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
