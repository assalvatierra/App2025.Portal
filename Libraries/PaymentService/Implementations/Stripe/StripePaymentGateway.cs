using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PaymentService.Abstractions;
using PaymentService.Abstractions.DTOs;
using PaymentService.Abstractions.DTOs.Enums;
using PaymentService.Configuration;

namespace PaymentService.Implementations.Stripe;

public sealed class StripePaymentGateway : IPaymentGateway
{
    private const string StripeApiBaseUrl = "https://api.stripe.com";

    private readonly HttpClient _httpClient;
    private readonly StripeOptions _options;

    public StripePaymentGateway(HttpClient httpClient, StripeOptions options)
    {
        _httpClient = httpClient;
        _options = options;

        _httpClient.BaseAddress ??= new Uri(StripeApiBaseUrl);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
    }

    public async Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        var amountInMinorUnits = ToMinorUnits(request.Amount);
        var payload = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl,
            ["client_reference_id"] = request.ReservationId,
            ["line_items[0][quantity]"] = "1",
            ["line_items[0][price_data][currency]"] = request.Currency.ToLowerInvariant(),
            ["line_items[0][price_data][unit_amount]"] = amountInMinorUnits.ToString(CultureInfo.InvariantCulture),
            ["line_items[0][price_data][product_data][name]"] = request.Description
        };

        var expiresAt = request.ExpiresAt.ToUnixTimeSeconds();
        if (expiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            payload["expires_at"] = expiresAt.ToString(CultureInfo.InvariantCulture);
        }

        using var response = await _httpClient.PostAsync("/v1/checkout/sessions", new FormUrlEncodedContent(payload), cancellationToken);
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
        var root = json.RootElement;

        return new CreatePaymentResult
        {
            Success = true,
            ProviderReference = root.GetProperty("id").GetString() ?? string.Empty,
            CheckoutUrl = root.GetProperty("url").GetString() ?? string.Empty,
            ExpiresAt = root.TryGetProperty("expires_at", out var expiresAtValue)
                ? DateTimeOffset.FromUnixTimeSeconds(expiresAtValue.GetInt64())
                : null
        };
    }

    public async Task<PaymentStatusResult> GetPaymentStatusAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"/v1/checkout/sessions/{Uri.EscapeDataString(providerReference)}", cancellationToken);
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
        var root = json.RootElement;
        var paymentStatus = root.TryGetProperty("payment_status", out var paymentStatusElement)
            ? paymentStatusElement.GetString()
            : null;
        var checkoutStatus = root.TryGetProperty("status", out var checkoutStatusElement)
            ? checkoutStatusElement.GetString()
            : null;

        return new PaymentStatusResult
        {
            ProviderReference = root.GetProperty("id").GetString() ?? providerReference,
            ProviderPaymentReference = root.TryGetProperty("payment_intent", out var paymentIntent)
                ? paymentIntent.GetString()
                : null,
            Status = MapStripeStatus(paymentStatus, checkoutStatus),
            Amount = root.TryGetProperty("amount_total", out var amountTotal)
                ? amountTotal.GetDecimal() / 100m
                : 0m,
            Currency = root.TryGetProperty("currency", out var currency)
                ? currency.GetString()?.ToUpperInvariant() ?? string.Empty
                : string.Empty,
            PaidAt = paymentStatus == "paid" ? DateTimeOffset.UtcNow : null
        };
    }

    public async Task<bool> ExpirePaymentAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsync(
            $"/v1/checkout/sessions/{Uri.EscapeDataString(providerReference)}/expire",
            new FormUrlEncodedContent(new Dictionary<string, string>()),
            cancellationToken);

        return response.IsSuccessStatusCode;
    }

    public async Task<RefundResult> RefundPaymentAsync(RefundPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["payment_intent"] = request.ProviderPaymentReference
        };

        if (request.Amount.HasValue)
        {
            payload["amount"] = ToMinorUnits(request.Amount.Value).ToString(CultureInfo.InvariantCulture);
        }

        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            payload["reason"] = "requested_by_customer";
        }

        using var response = await _httpClient.PostAsync("/v1/refunds", new FormUrlEncodedContent(payload), cancellationToken);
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
        var root = json.RootElement;

        return new RefundResult
        {
            Success = true,
            RefundReference = root.GetProperty("id").GetString() ?? string.Empty
        };
    }

    public Task<PaymentWebhookEvent> ProcessWebhookAsync(string payload, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken = default)
    {
        var signature = GetHeaderValue(headers, "Stripe-Signature");
        if (!VerifyStripeSignature(payload, signature, _options.WebhookSecret))
        {
            throw new InvalidOperationException("Invalid Stripe webhook signature.");
        }

        using var json = JsonDocument.Parse(payload);
        var root = json.RootElement;
        var eventType = root.GetProperty("type").GetString() ?? string.Empty;
        var eventId = root.GetProperty("id").GetString() ?? string.Empty;
        var created = root.TryGetProperty("created", out var createdValue)
            ? DateTimeOffset.FromUnixTimeSeconds(createdValue.GetInt64())
            : DateTimeOffset.UtcNow;

        var dataObject = root.GetProperty("data").GetProperty("object");

        var providerReference = dataObject.TryGetProperty("id", out var checkoutId)
            ? checkoutId.GetString() ?? string.Empty
            : string.Empty;

        var providerPaymentReference = dataObject.TryGetProperty("payment_intent", out var paymentIntent)
            ? paymentIntent.GetString()
            : null;

        var amount = dataObject.TryGetProperty("amount_total", out var amountTotal)
            ? amountTotal.GetDecimal() / 100m
            : 0m;

        var currency = dataObject.TryGetProperty("currency", out var currencyValue)
            ? currencyValue.GetString()?.ToUpperInvariant() ?? string.Empty
            : string.Empty;

        var webhookEvent = new PaymentWebhookEvent
        {
            ProviderEventId = eventId,
            ProviderReference = providerReference,
            ProviderPaymentReference = providerPaymentReference,
            Status = MapStripeEventStatus(eventType, dataObject),
            Amount = amount,
            Currency = currency,
            OccurredAt = created
        };

        return Task.FromResult(webhookEvent);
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

    private static bool VerifyStripeSignature(string payload, string? signatureHeader, string webhookSecret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(webhookSecret))
        {
            return false;
        }

        var parts = signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var timestamp = parts.FirstOrDefault(x => x.StartsWith("t=", StringComparison.Ordinal))?.Substring(2);
        var expectedSignature = parts.FirstOrDefault(x => x.StartsWith("v1=", StringComparison.Ordinal))?.Substring(3);

        if (string.IsNullOrWhiteSpace(timestamp) || string.IsNullOrWhiteSpace(expectedSignature))
        {
            return false;
        }

        var signedPayload = $"{timestamp}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(webhookSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload));
        var computedSignature = Convert.ToHexString(hash).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedSignature),
            Encoding.UTF8.GetBytes(expectedSignature));
    }

    private static PaymentStatus MapStripeStatus(string? paymentStatus, string? checkoutStatus)
    {
        if (string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentStatus.Paid;
        }

        if (string.Equals(checkoutStatus, "expired", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentStatus.Expired;
        }

        if (string.Equals(checkoutStatus, "open", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentStatus.Pending;
        }

        if (string.Equals(checkoutStatus, "complete", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(paymentStatus, "unpaid", StringComparison.OrdinalIgnoreCase)
                ? PaymentStatus.Failed
                : PaymentStatus.Processing;
        }

        return PaymentStatus.Unknown;
    }

    private static PaymentStatus MapStripeEventStatus(string eventType, JsonElement dataObject)
    {
        return eventType switch
        {
            "checkout.session.completed" => PaymentStatus.Paid,
            "checkout.session.expired" => PaymentStatus.Expired,
            "checkout.session.async_payment_failed" => PaymentStatus.Failed,
            "charge.refunded" => PaymentStatus.Refunded,
            _ => dataObject.TryGetProperty("payment_status", out var paymentStatus)
                && string.Equals(paymentStatus.GetString(), "paid", StringComparison.OrdinalIgnoreCase)
                    ? PaymentStatus.Paid
                    : PaymentStatus.Unknown
        };
    }
}
