namespace PaymentService.Configuration;

public sealed class PayMongoOptions
{
    public const string SectionName = "Payments:PayMongo";

    public string SecretKey { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;
}
