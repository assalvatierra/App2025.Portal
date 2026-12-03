namespace PaymentService.Abstractions.DTOs;

public class RefundResult
{
    public bool Success { get; set; }

    public string RefundReference { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }
}
