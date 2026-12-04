//using Microsoft.AspNetCore.Mvc;
//using PaymentService;
//using PaymentService.Abstractions;

//namespace Portal.Controllers;

//[ApiController]
//[Route("api/payments/webhooks")]
//public sealed class PaymentWebhookController : ControllerBase
//{
//    private readonly Func<PaymentProvider, IPaymentGateway> _paymentGatewayFactory;
//    private readonly ILogger<PaymentWebhookController> _logger;

//    public PaymentWebhookController(
//        Func<PaymentProvider, IPaymentGateway> paymentGatewayFactory,
//        ILogger<PaymentWebhookController> logger)
//    {
//        _paymentGatewayFactory = paymentGatewayFactory;
//        _logger = logger;
//    }

//    [HttpPost("{provider}")]
//    public async Task<IActionResult> Receive(
//        [FromRoute] string provider,
//        CancellationToken cancellationToken)
//    {
//        if (!TryResolveProvider(provider, out var paymentProvider))
//        {
//            return BadRequest(new { message = "Unsupported payment provider." });
//        }

//        string payload;
//        using (var reader = new StreamReader(Request.Body))
//        {
//            payload = await reader.ReadToEndAsync(cancellationToken);
//        }

//        var headers = Request.Headers.ToDictionary(
//            x => x.Key,
//            x => x.Value.ToString(),
//            StringComparer.OrdinalIgnoreCase);

//        try
//        {
//            var gateway = _paymentGatewayFactory(paymentProvider);
//            var webhookEvent = await gateway.ProcessWebhookAsync(payload, headers, cancellationToken);

//            _logger.LogInformation(
//                "Processed payment webhook. Provider: {Provider}, EventId: {EventId}, Reference: {Reference}, Status: {Status}",
//                provider,
//                webhookEvent.ProviderEventId,
//                webhookEvent.ProviderReference,
//                webhookEvent.Status);

//            return Ok(new
//            {
//                received = true,
//                webhookEvent.ProviderEventId
//            });
//        }
//        catch (InvalidOperationException ex)
//        {
//            _logger.LogWarning(ex, "Webhook signature validation failed for provider {Provider}", provider);
//            return Unauthorized(new { message = "Invalid webhook signature." });
//        }
//    }

//    private static bool TryResolveProvider(string provider, out PaymentProvider paymentProvider)
//    {
//        if (string.Equals(provider, "stripe", StringComparison.OrdinalIgnoreCase))
//        {
//            paymentProvider = PaymentProvider.Stripe;
//            return true;
//        }

//        if (string.Equals(provider, "paymongo", StringComparison.OrdinalIgnoreCase))
//        {
//            paymentProvider = PaymentProvider.PayMongo;
//            return true;
//        }

//        paymentProvider = default;
//        return false;
//    }
//}
