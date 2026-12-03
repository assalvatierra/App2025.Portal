namespace PaymentService.Abstractions.DTOs.Enums;

public enum PaymentStatus
{
    Pending,
    Processing,
    Paid,
    Failed,
    Expired,
    Cancelled,
    Refunded,
    Unknown
}
