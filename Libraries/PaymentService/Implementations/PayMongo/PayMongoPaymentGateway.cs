using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PaymentService.Abstractions;
using PaymentService.Abstractions.DTOs;
using PaymentService.Abstractions.DTOs.Enums;
using PaymentService.Configuration;

namespace PaymentService.Implementations.PayMongo;

public sealed class PayMongoPaymentGateway : IPaymentGateway
{
    private const string PayMongoApiBaseUrl = "https://api.paymongo.com/v1/";

    private readonly HttpClient _httpClient;
    private readonly PayMongoOptions _options;

    public PayMongoPaymentGateway(HttpClient httpClient, PayMongoOptions options)
    {
        _httpClient = httpClient;
        _options = options;

        _httpClient.BaseAddress ??= new Uri(PayMongoApiBaseUrl);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", BuildBasicToken(_options.SecretKey));
    }

    public async Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            data = new
            {
                attributes = new
                {
                    amount = ToMinorUnits(request.Amount),
                    currency = request.Currency.ToUpperInvariant(),
                    description = request.Description,
                    remarks = request.ReservationId,
                    metadata = new
                    {
                        reservation_id = request.ReservationId,
                        customer_name = request.CustomerName,
                        customer_email = request.CustomerEmail
                    },
                    redirect = new
                    {
                        success = request.SuccessUrl,
                        failed = request.CancelUrl
                    }
                }
            }
        };

        using var response = await _httpClient.PostAsJsonAsync("payment_links", payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new CreatePaymentResult
            {
                Success = false,
                ErrorMessage = body
            };
        }

        using var json = JsonDocument.Parse(body);
        var data = json.RootElement.GetProperty("data");
        var attributes = data.GetProperty("attributes");

        return new CreatePaymentResult
        {
            Success = true,
            ProviderReference = data.GetProperty("id").GetString() ?? string.Empty,
            CheckoutUrl = attributes.TryGetProperty("checkout_url", out var checkoutUrl)
                ? checkoutUrl.GetString() ?? string.Empty
                : string.Empty,
            ExpiresAt = request.ExpiresAt
        };
    }

    public async Task<PaymentStatusResult> GetPaymentStatusAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"payment_links/{Uri.EscapeDataString(providerReference)}", cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new PaymentStatusResult
            {
                ProviderReference = providerReference,
                Status = PaymentStatus.Unknown
            };
        }

        using var json = JsonDocument.Parse(body);
        var data = json.RootElement.GetProperty("data");
        var attributes = data.GetProperty("attributes");

        var payments = attributes.TryGetProperty("payments", out var paymentsElement)
            ? paymentsElement
            : default;

        string? paymentReference = null;
        DateTimeOffset? paidAt = null;

        if (payments.ValueKind == JsonValueKind.Array && payments.GetArrayLength() > 0)
        {
            var latestPayment = payments[0];
            paymentReference = latestPayment.TryGetProperty("id", out var paymentId)
                ? paymentId.GetString()
                : null;

            if (latestPayment.TryGetProperty("attributes", out var latestPaymentAttributes)
                && latestPaymentAttributes.TryGetProperty("paid_at", out var paidAtValue)
                && paidAtValue.TryGetDateTimeOffset(out var paidAtDate))
            {
                paidAt = paidAtDate;
            }
        }

        var archived = attributes.TryGetProperty("archived", out var archivedValue) && archivedValue.GetBoolean();
        var status = attributes.TryGetProperty("status", out var statusValue)
            ? statusValue.GetString()
            : null;

        return new PaymentStatusResult
        {
            ProviderReference = data.GetProperty("id").GetString() ?? providerReference,
            ProviderPaymentReference = paymentReference,
            Status = MapPayMongoStatus(status, archived),
            Amount = attributes.TryGetProperty("amount", out var amount)
                ? amount.GetDecimal() / 100m
                : 0m,
            Currency = attributes.TryGetProperty("currency", out var currency)
                ? currency.GetString()?.ToUpperInvariant() ?? string.Empty
                : string.Empty,
            PaidAt = paidAt
        };
    }

    public async Task<bool> ExpirePaymentAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            data = new
            {
                attributes = new
                {
                    archived = true
                }
            }
        };

        using var response = await _httpClient.PostAsJsonAsync(
            $"payment_links/{Uri.EscapeDataString(providerReference)}/archive",
            payload,
            cancellationToken);

        return response.IsSuccessStatusCode;
    }

    public async Task<RefundResult> RefundPaymentAsync(RefundPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            data = new
            {
                attributes = new
                {
                    amount = request.Amount.HasValue ? ToMinorUnits(request.Amount.Value) : (long?)null,
                    payment_id = request.ProviderPaymentReference,
                    reason = string.IsNullOrWhiteSpace(request.Reason) ? "requested_by_customer" : request.Reason,
                    notes = request.Reason,
                    currency = "PHP"
                }
            }
        };

        using var response = await _httpClient.PostAsJsonAsync("refunds", payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new RefundResult
            {
                Success = false,
                ErrorMessage = body
            };
        }

        using var json = JsonDocument.Parse(body);
        var data = json.RootElement.GetProperty("data");

        return new RefundResult
        {
            Success = true,
            RefundReference = data.GetProperty("id").GetString() ?? string.Empty
        };
    }

    public Task<PaymentWebhookEvent> ProcessWebhookAsync(string payload, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken = default)
    {
        var signature = GetHeaderValue(headers, "paymongo-signature");
        if (!VerifyPayMongoSignature(payload, signature, _options.WebhookSecret))
        {
            throw new InvalidOperationException("Invalid PayMongo webhook signature.");
        }

        using var json = JsonDocument.Parse(payload);
        var data = json.RootElement.GetProperty("data");
        var attributes = data.GetProperty("attributes");

        var eventType = attributes.TryGetProperty("type", out var typeValue)
            ? typeValue.GetString() ?? string.Empty
            : string.Empty;

        var occurredAt = attributes.TryGetProperty("created_at", out var createdAtValue)
            ? ParseDateTimeOffset(createdAtValue)
            : DateTimeOffset.UtcNow;

        var resource = attributes.TryGetProperty("data", out var resourceData)
            ? resourceData
            : default;

        var resourceAttributes = resource.ValueKind == JsonValueKind.Object
            && resource.TryGetProperty("attributes", out var resourceAttributesElement)
            ? resourceAttributesElement
            : default;

        var providerReference = resourceAttributes.ValueKind == JsonValueKind.Object
            && resourceAttributes.TryGetProperty("payment_link_id", out var paymentLinkId)
            ? paymentLinkId.GetString() ?? string.Empty
            : string.Empty;

        var providerPaymentReference = resource.ValueKind == JsonValueKind.Object
            && resource.TryGetProperty("id", out var paymentId)
            ? paymentId.GetString()
            : null;

        var amount = resourceAttributes.ValueKind == JsonValueKind.Object
            && resourceAttributes.TryGetProperty("amount", out var amountValue)
            ? amountValue.GetDecimal() / 100m
            : 0m;

        var currency = resourceAttributes.ValueKind == JsonValueKind.Object
            && resourceAttributes.TryGetProperty("currency", out var currencyValue)
            ? currencyValue.GetString()?.ToUpperInvariant() ?? string.Empty
            : string.Empty;

        var webhookEvent = new PaymentWebhookEvent
        {
            ProviderEventId = data.GetProperty("id").GetString() ?? string.Empty,
            ProviderReference = providerReference,
            ProviderPaymentReference = providerPaymentReference,
            Status = MapPayMongoEventStatus(eventType),
            Amount = amount,
            Currency = currency,
            OccurredAt = occurredAt
        };

        return Task.FromResult(webhookEvent);
    }

    private static string BuildBasicToken(string secretKey)
    {
        var raw = $"{secretKey}:";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    private static long ToMinorUnits(decimal amount)
    {
        return (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
    }

    private static string? GetHeaderValue(IReadOnlyDictionary<string, string> headers, string key)
    {
        if (headers.TryGetValue(key, out var value))
        {
            return value;
        }

        var matched = headers.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        return matched.Equals(default(KeyValuePair<string, string>)) ? null : matched.Value;
    }

    private static bool VerifyPayMongoSignature(string payload, string? signatureHeader, string webhookSecret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(webhookSecret))
        {
            return false;
        }

        var signatureValue = ExtractSignature(signatureHeader);
        if (string.IsNullOrWhiteSpace(signatureValue))
        {
            return false;
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(webhookSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        var computedSignature = Convert.ToHexString(hash).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedSignature),
            Encoding.UTF8.GetBytes(signatureValue));
    }

    private static string? ExtractSignature(string signatureHeader)
    {
        var parts = signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var prefixed = parts.FirstOrDefault(x => x.StartsWith("v1=", StringComparison.OrdinalIgnoreCase))
            ?? parts.FirstOrDefault(x => x.StartsWith("s=", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(prefixed))
        {
            return prefixed[(prefixed.IndexOf('=') + 1)..];
        }

        return parts.Length == 1 ? parts[0] : null;
    }

    private static DateTimeOffset ParseDateTimeOffset(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Number => DateTimeOffset.FromUnixTimeSeconds(value.GetInt64()),
            JsonValueKind.String when DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                => parsed,
            _ => DateTimeOffset.UtcNow
        };
    }

    private static PaymentStatus MapPayMongoStatus(string? status, bool archived)
    {
        if (string.Equals(status, "paid", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentStatus.Paid;
        }

        if (archived)
        {
            return PaymentStatus.Expired;
        }

        if (string.Equals(status, "unpaid", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentStatus.Pending;
        }

        return PaymentStatus.Unknown;
    }

    private static PaymentStatus MapPayMongoEventStatus(string eventType)
    {
        return eventType switch
        {
            "link.payment.paid" => PaymentStatus.Paid,
            "payment.paid" => PaymentStatus.Paid,
            "payment.failed" => PaymentStatus.Failed,
            "refund.updated" => PaymentStatus.Refunded,
            _ => PaymentStatus.Unknown
        };
    }
}
