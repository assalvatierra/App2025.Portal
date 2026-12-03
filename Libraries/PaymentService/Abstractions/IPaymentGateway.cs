using PaymentService.Abstractions.DTOs;

namespace PaymentService.Abstractions;

public interface IPaymentGateway
{
    Task<CreatePaymentResult> CreatePaymentAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<PaymentStatusResult> GetPaymentStatusAsync(
        string providerReference,
        CancellationToken cancellationToken = default);

    Task<bool> ExpirePaymentAsync(
        string providerReference,
        CancellationToken cancellationToken = default);

    Task<RefundResult> RefundPaymentAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<PaymentWebhookEvent> ProcessWebhookAsync(
        string payload,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default);
}
