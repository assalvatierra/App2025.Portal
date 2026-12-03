namespace PaymentService.Configuration;

public sealed class StripeOptions
{
    public const string SectionName = "Payments:Stripe";

    public string ApiKey { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;
}
