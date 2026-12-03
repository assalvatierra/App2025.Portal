# PaymentService Implementation

## Overview

The **PaymentService** is a provider-independent payment abstraction layer that enables multi-provider payment processing with unified interfaces and data contracts. It currently supports **Stripe** and **PayMongo** as payment providers, allowing the Portal application to switch between or use multiple providers without changing business logic.

### Key Characteristics
- **Provider-agnostic**: Normalized DTOs and unified `IPaymentGateway` interface
- **Extensible**: New payment providers can be added without modifying existing code
- **Configurable**: Provider selection via Dependency Injection with factory pattern
- **Webhook-integrated**: Built-in webhook signature verification and event normalization
- **Type-safe**: Strongly-typed enums for payment statuses and results

---

## Architecture

### Project Structure

```
Libraries/
└── PaymentService/
	├── Abstractions/
	│   ├── IPaymentGateway.cs          # Core payment interface contract
	│   └── DTOs/                        # Normalized data contracts
	│       ├── CreatePaymentRequest.cs
	│       ├── CreatePaymentResult.cs
	│       ├── PaymentStatusResult.cs
	│       ├── PaymentWebhookEvent.cs
	│       ├── RefundPaymentRequest.cs
	│       ├── RefundResult.cs
	│       └── Enums/
	│           └── PaymentStatus.cs
	├── Configuration/
	│   ├── StripeOptions.cs             # Stripe configuration contract
	│   └── PayMongoOptions.cs           # PayMongo configuration contract
	├── Implementations/
	│   ├── Stripe/
	│   │   └── StripePaymentGateway.cs  # Stripe implementation
	│   └── PayMongo/
	│       └── PayMongoPaymentGateway.cs # PayMongo implementation
	├── DependencyInjection.cs           # DI registration & provider factory
	└── PaymentService.csproj

Controllers/
└── PaymentWebhookController.cs         # Portal webhook REST endpoint
```

### Core Concepts

#### 1. **IPaymentGateway Interface**
The unified payment contract that all providers must implement:

```csharp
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
```

#### 2. **Normalized DTOs**
Application-level data contracts independent of provider-specific schemas:

- **CreatePaymentRequest**: Initiate a new payment
  - `ReservationId`: Unique identifier for the reservation
  - `Description`: Payment description
  - `CustomerName` / `CustomerEmail`: Customer information
  - `Amount`: Payment amount
  - `Currency`: ISO 4217 code (default: PHP)
  - `SuccessUrl` / `CancelUrl`: Redirect URLs
  - `ExpiresAt`: Checkout session expiration time

- **CreatePaymentResult**: Response from payment creation
  - `Success`: Operation status
  - `ProviderReference`: Provider-specific checkout/payment ID
  - `CheckoutUrl`: URL for customer to complete payment
  - `ExpiresAt`: Session expiration timestamp
  - `ErrorMessage`: Failure details if applicable

- **PaymentStatusResult**: Current payment state
  - `ProviderReference`: Provider's checkout/payment ID
  - `ProviderPaymentReference`: Provider's transaction/charge ID (if paid)
  - `Status`: Normalized `PaymentStatus` enum
  - `Amount` / `Currency`: Payment amount
  - `PaidAt`: Timestamp when payment was completed

- **PaymentWebhookEvent**: Parsed webhook event
  - `Provider`: Which provider sent the webhook
  - `EventType`: Event category (payment.paid, payment.failed, refund.updated, etc.)
  - `ProviderReference`: Checkout/payment ID
  - `ProviderPaymentReference`: Transaction ID
  - `Status`: Normalized payment status
  - `Timestamp`: Event occurrence time

#### 3. **PaymentStatus Enum**
```csharp
public enum PaymentStatus
{
	Pending,      // Payment awaiting customer interaction
	Processing,   // Payment being processed by provider
	Paid,         // Payment successfully completed
	Failed,       // Payment attempt failed
	Expired,      // Checkout session expired
	Cancelled,    // Payment cancelled by customer or system
	Refunded,     // Payment refunded
	Unknown       // Status could not be determined
}
```

#### 4. **PaymentProvider Enum**
```csharp
public enum PaymentProvider
{
	Stripe,       // Stripe payment platform
	PayMongo      // PayMongo payment platform
}
```

---

## Provider Implementations

### Stripe Integration

**File**: `Libraries/PaymentService/Implementations/Stripe/StripePaymentGateway.cs`

#### Configuration
- **Endpoint**: `https://api.stripe.com`
- **Config Section**: `Payments:Stripe`
- **Required Settings**:
  - `ApiKey`: Stripe API key for authentication
  - `WebhookSecret`: Secret for webhook signature verification

#### Implementation Details
- Uses direct **HttpClient** calls (no Stripe SDK)
- **Checkout Sessions API**: Creates payment sessions for checkout flows
- **Status Endpoints**: Queries session and charge status
- **Webhook Verification**: HMACSHA256 signature validation
- **Expiration**: Expires checkout sessions via API
- **Refunds**: Issues refunds via Stripe refund endpoint

#### Event Mapping
- `charge.succeeded` → `PaymentStatus.Paid`
- `charge.failed` → `PaymentStatus.Failed`
- `charge.refunded` → `PaymentStatus.Refunded`
- Session expires → `PaymentStatus.Expired`

---

### PayMongo Integration

**File**: `Libraries/PaymentService/Implementations/PayMongo/PayMongoPaymentGateway.cs`

#### Configuration
- **Endpoint**: `https://api.paymongo.com/v1`
- **Config Section**: `Payments:PayMongo`
- **Required Settings**:
  - `SecretKey`: PayMongo API key for authentication
  - `WebhookSecret`: Secret for webhook signature verification

#### Implementation Details
- Uses direct **HttpClient** calls with `System.Net.Http.Json` extension methods
- **Payment Links API**: Creates time-limited payment links
- **Link Status**: Queries payment link and transaction status
- **Archive/Expire**: Archives payment links to expire them
- **Webhook Verification**: HMAC-SHA256 signature validation
- **Refunds**: Issues refunds via PayMongo refund endpoint

#### Event Mapping
- `link.payment.paid` → `PaymentStatus.Paid`
- `payment.paid` → `PaymentStatus.Paid`
- `payment.failed` → `PaymentStatus.Failed`
- `refund.updated` → `PaymentStatus.Refunded`
- Archived link → `PaymentStatus.Expired`

---

## Dependency Injection & Registration

**File**: `Libraries/PaymentService/DependencyInjection.cs`

### How It Works

The `AddPaymentService` extension method registers all payment infrastructure:

```csharp
public static IServiceCollection AddPaymentService(
	this IServiceCollection services,
	IConfiguration configuration)
{
	// Bind configuration options
	services.Configure<StripeOptions>(
		configuration.GetSection(StripeOptions.SectionName));
	services.Configure<PayMongoOptions>(
		configuration.GetSection(PayMongoOptions.SectionName));

	// Register Stripe with typed HttpClient
	services.AddHttpClient<StripePaymentGateway>()
		.AddTypedClient((httpClient, serviceProvider) =>
			new StripePaymentGateway(
				httpClient,
				serviceProvider.GetRequiredService<IOptions<StripeOptions>>().Value));

	// Register PayMongo with typed HttpClient
	services.AddHttpClient<PayMongoPaymentGateway>()
		.AddTypedClient((httpClient, serviceProvider) =>
			new PayMongoPaymentGateway(
				httpClient,
				serviceProvider.GetRequiredService<IOptions<PayMongoOptions>>().Value));

	// Register factory for provider selection
	services.AddTransient<Func<PaymentProvider, IPaymentGateway>>(
		serviceProvider => provider => provider switch
		{
			PaymentProvider.Stripe => serviceProvider.GetRequiredService<StripePaymentGateway>(),
			PaymentProvider.PayMongo => serviceProvider.GetRequiredService<PayMongoPaymentGateway>(),
			_ => throw new ArgumentOutOfRangeException(nameof(provider), provider, 
				"Unsupported payment provider.")
		});

	return services;
}
```

### Integration in Portal

**File**: `Program.cs`

```csharp
// Add using statement
using PaymentService;

// Register PaymentService in DI container
builder.Services.AddPaymentService(builder.Configuration);

// Ensure MapControllers() is called to enable webhook routes
app.MapControllers();
```

---

## Configuration

### appsettings.json Structure

```json
{
  "Payments": {
	"Stripe": {
	  "ApiKey": "sk_live_..." or "sk_test_...",
	  "WebhookSecret": "whsec_..." or "wh_secret_..."
	},
	"PayMongo": {
	  "SecretKey": "sk_..." (Base64 encoded),
	  "WebhookSecret": "whsec_..."
	}
  }
}
```

### Environment Configuration

Store sensitive keys in user secrets or environment variables:

```powershell
# .NET User Secrets (Development)
dotnet user-secrets set "Payments:Stripe:ApiKey" "sk_test_..."
dotnet user-secrets set "Payments:Stripe:WebhookSecret" "whsec_test_..."
dotnet user-secrets set "Payments:PayMongo:SecretKey" "base64_encoded_key"
dotnet user-secrets set "Payments:PayMongo:WebhookSecret" "whsec_..."
```

---

## Webhook Processing

### PaymentWebhookController

**File**: `Controllers/PaymentWebhookController.cs`

Endpoint: `POST /api/payments/webhooks/{provider}`

#### Route Parameters
- `provider`: Payment provider identifier (`stripe` or `paymongo`, case-insensitive)

#### Request
- **Headers**: Include webhook signature headers for verification
- **Body**: Raw JSON payload from payment provider

#### Responses
- **200 OK**: Webhook processed successfully
- **401 Unauthorized**: Invalid signature or provider not found
- **400 Bad Request**: Malformed webhook data

#### Example Usage

```csharp
// Inject the factory
private readonly Func<PaymentProvider, IPaymentGateway> _paymentGatewayFactory;

// Get the appropriate provider implementation
var gateway = _paymentGatewayFactory(PaymentProvider.Stripe);

// Process webhook
var webhookEvent = await gateway.ProcessWebhookAsync(
	payload: requestBody,
	headers: headersDict,
	cancellationToken: cancellationToken);

// Handle event based on type and status
if (webhookEvent.EventType == "charge.succeeded")
{
	// Update reservation/order as paid
	// Trigger downstream business logic
}
```

---

## Usage Guide

### Creating a Payment

```csharp
// Inject the factory
private readonly Func<PaymentProvider, IPaymentGateway> _paymentGatewayFactory;

// Create a payment
var request = new CreatePaymentRequest
{
	ReservationId = "RES-12345",
	Description = "Hotel Reservation",
	CustomerName = "John Doe",
	CustomerEmail = "john@example.com",
	Amount = 5000m,
	Currency = "PHP",
	SuccessUrl = "https://yoursite.com/checkout/success",
	CancelUrl = "https://yoursite.com/checkout/cancel",
	ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
};

// Use Stripe
var gateway = _paymentGatewayFactory(PaymentProvider.Stripe);
var result = await gateway.CreatePaymentAsync(request);

if (result.Success)
{
	// Redirect user to result.CheckoutUrl
	return Redirect(result.CheckoutUrl);
}
else
{
	// Handle error: result.ErrorMessage
	ModelState.AddModelError("Payment", result.ErrorMessage);
}
```

### Checking Payment Status

```csharp
var gateway = _paymentGatewayFactory(PaymentProvider.Stripe);
var status = await gateway.GetPaymentStatusAsync("checkout_session_id");

if (status.Status == PaymentStatus.Paid)
{
	// Mark reservation as paid
	// Send confirmation email
}
else if (status.Status == PaymentStatus.Failed)
{
	// Notify customer of failed payment
}
else if (status.Status == PaymentStatus.Expired)
{
	// Offer customer to create new payment
}
```

### Issuing a Refund

```csharp
var request = new RefundPaymentRequest
{
	ProviderReference = "charge_id_from_payment_gateway",
	Amount = 5000m,
	Reason = "Customer request"
};

var gateway = _paymentGatewayFactory(PaymentProvider.PayMongo);
var result = await gateway.RefundPaymentAsync(request);

if (result.Success)
{
	// Update reservation status to refunded
	// Send refund confirmation
}
else
{
	// Handle refund failure: result.ErrorMessage
}
```

### Expiring a Payment

```csharp
var gateway = _paymentGatewayFactory(PaymentProvider.Stripe);
var success = await gateway.ExpirePaymentAsync("checkout_session_id");

if (success)
{
	// Mark checkout session as expired
}
```

---

## Adding a New Payment Provider

### Steps to Add Support for PayPal (Example)

1. **Create Configuration Class**
   ```csharp
   // Libraries/PaymentService/Configuration/PayPalOptions.cs
   public class PayPalOptions
   {
	   public const string SectionName = "Payments:PayPal";
	   public string ClientId { get; set; } = string.Empty;
	   public string ClientSecret { get; set; } = string.Empty;
	   public string WebhookSecret { get; set; } = string.Empty;
   }
   ```

2. **Implement IPaymentGateway**
   ```csharp
   // Libraries/PaymentService/Implementations/PayPal/PayPalPaymentGateway.cs
   public class PayPalPaymentGateway : IPaymentGateway
   {
	   private readonly HttpClient _httpClient;
	   private readonly PayPalOptions _options;

	   public PayPalPaymentGateway(HttpClient httpClient, PayPalOptions options)
	   {
		   _httpClient = httpClient;
		   _options = options;
	   }

	   public async Task<CreatePaymentResult> CreatePaymentAsync(
		   CreatePaymentRequest request,
		   CancellationToken cancellationToken = default)
	   {
		   // Implementation
	   }

	   // Implement other methods...
   }
   ```

3. **Register in DependencyInjection.cs**
   ```csharp
   public enum PaymentProvider
   {
	   Stripe,
	   PayMongo,
	   PayPal  // Add new provider
   }

   // In AddPaymentService method:
   services.Configure<PayPalOptions>(
	   configuration.GetSection(PayPalOptions.SectionName));

   services.AddHttpClient<PayPalPaymentGateway>()
	   .AddTypedClient((httpClient, serviceProvider) =>
		   new PayPalPaymentGateway(
			   httpClient,
			   serviceProvider.GetRequiredService<IOptions<PayPalOptions>>().Value));

   services.AddTransient<Func<PaymentProvider, IPaymentGateway>>(
	   serviceProvider => provider => provider switch
	   {
		   PaymentProvider.Stripe => serviceProvider.GetRequiredService<StripePaymentGateway>(),
		   PaymentProvider.PayMongo => serviceProvider.GetRequiredService<PayMongoPaymentGateway>(),
		   PaymentProvider.PayPal => serviceProvider.GetRequiredService<PayPalPaymentGateway>(),
		   _ => throw new ArgumentOutOfRangeException(...)
	   });
   ```

4. **Add Configuration**
   ```json
   {
	 "Payments": {
	   "PayPal": {
		 "ClientId": "your_client_id",
		 "ClientSecret": "your_client_secret",
		 "WebhookSecret": "your_webhook_secret"
	   }
	 }
   }
   ```

---

## Security Considerations

### Webhook Signature Verification
Every webhook request **must** be verified before processing to ensure it originated from the legitimate payment provider:

- **Stripe**: Uses HMACSHA256 with the `Stripe-Signature` header
- **PayMongo**: Uses HMAC-SHA256 with the `X-Paymongo-Signature` header
- **Implementations**: Both gateways verify signatures in `ProcessWebhookAsync()`

### API Key Management
- Never commit API keys to version control
- Use environment variables or .NET User Secrets in development
- Use Azure Key Vault in production
- Regenerate keys if compromised
- Use restricted API keys with minimal required permissions

### HTTPS Only
- All payment endpoints require HTTPS
- Webhook endpoints must be publicly accessible via HTTPS
- Configure webhooks with HTTPS URLs at provider dashboards

### Secure Storage
- Do not store sensitive payment data (card numbers, PII)
- Store only provider references and amounts
- Log only non-sensitive details

---

## Testing

### Unit Testing Payment Gateways

```csharp
[TestClass]
public class StripePaymentGatewayTests
{
	private Mock<HttpClient> _httpClientMock;
	private StripePaymentGateway _gateway;
	private StripeOptions _options;

	[TestInitialize]
	public void Setup()
	{
		_options = new StripeOptions
		{
			ApiKey = "sk_test_...",
			WebhookSecret = "whsec_test_..."
		};
		_httpClientMock = new Mock<HttpClient>();
		_gateway = new StripePaymentGateway(_httpClientMock.Object, _options);
	}

	[TestMethod]
	public async Task CreatePaymentAsync_WithValidRequest_ReturnsSuccess()
	{
		// Arrange
		var request = new CreatePaymentRequest
		{
			ReservationId = "RES-001",
			Amount = 1000m
		};

		// Act
		var result = await _gateway.CreatePaymentAsync(request);

		// Assert
		Assert.IsTrue(result.Success);
		Assert.IsNotNull(result.CheckoutUrl);
	}
}
```

### Integration Testing with Webhooks

```csharp
[TestClass]
public class PaymentWebhookControllerTests
{
	[TestMethod]
	public async Task HandleWebhook_WithValidStripeSignature_Returns200()
	{
		// Arrange
		var payload = "{\"type\": \"charge.succeeded\", ...}";
		var headers = new Dictionary<string, string>
		{
			{ "Stripe-Signature", "t=123456789,v1=signature_hash" }
		};

		// Act
		var response = await _webhookController.HandleStripeWebhook(
			provider: "stripe",
			body: payload,
			headers: headers);

		// Assert
		Assert.AreEqual(StatusCodes.Status200OK, response.StatusCode);
	}

	[TestMethod]
	public async Task HandleWebhook_WithInvalidSignature_Returns401()
	{
		// Invalid signature should fail verification
	}
}
```

---

## Troubleshooting

### Common Issues

#### 1. "AddPaymentService not found" Error
- **Cause**: Missing `using PaymentService;` in Program.cs
- **Solution**: Add the using statement at the top of Program.cs

#### 2. "Unsupported payment provider" Exception
- **Cause**: PaymentProvider from request doesn't match enum values
- **Solution**: Ensure webhook routes pass valid provider names (lowercase: "stripe", "paymongo")

#### 3. Webhook Signature Verification Fails
- **Cause**: Wrong webhook secret or payload tampering
- **Solution**: 
  - Verify webhook secret matches provider dashboard
  - Ensure full raw request body is used for verification
  - Check that headers are parsed correctly

#### 4. HttpClient Timeout
- **Cause**: Payment provider API is unresponsive or network connectivity issues
- **Solution**: 
  - Implement retry logic with exponential backoff
  - Configure appropriate timeouts in HttpClient
  - Monitor payment provider status page

#### 5. Configuration Not Loading
- **Cause**: Missing or incorrectly formatted appsettings.json section
- **Solution**:
  - Verify JSON structure: `"Payments": { "Stripe": { "ApiKey": "..." } }`
  - Check appsettings file includes correct environment
  - Use `configuration.GetSection()` or debug IConfiguration in Startup

---

## Performance Optimization

### Best Practices

1. **Cache Payment Status**
   - Implement caching for recently checked statuses
   - Use cache expiration of 5-10 minutes for volatile data
   - Invalidate cache on webhook events

2. **Timeout Configuration**
   ```csharp
   services.AddHttpClient<StripePaymentGateway>()
	   .ConfigureHttpClient(client => 
	   {
		   client.Timeout = TimeSpan.FromSeconds(30);
	   })
   ```

3. **Retry Logic**
   - Stripe: Built-in exponential backoff (recommended)
   - PayMongo: Implement 3-5 retries with increasing delays

4. **Batch Operations**
   - Group refunds when processing multiple refunds
   - Use async/await to avoid blocking threads

---

## Deployment Checklist

- [ ] Configure API keys in production environment
- [ ] Set up webhook endpoints at provider dashboards
- [ ] Enable HTTPS only for payment endpoints
- [ ] Configure API key rotation policy
- [ ] Set up monitoring/alerting for failed payments
- [ ] Test webhooks with provider's webhook testing tools
- [ ] Document provider-specific requirements (IPs to whitelist, etc.)
- [ ] Set up payment status reconciliation job
- [ ] Configure logging for payment events
- [ ] Test failure scenarios (declined cards, network errors, etc.)

---

## Related Documentation

- [OpenTelemetry Architecture](../../instructions/OpenTelemetry/ARCHITECTURE.md)
- [MessageBroker Implementation](../../instructions/MessageBroker/implementation.md)
- [Project Structure](../../instructions/ProjectStructure.md)
- [Stripe API Documentation](https://stripe.com/docs/api)
- [PayMongo API Documentation](https://developers.paymongo.com)

---

## Support & Maintenance

For issues or questions:
1. Review this documentation
2. Check Stripe/PayMongo provider-specific documentation
3. Verify webhook delivery logs at provider dashboard
4. Enable detailed logging in PaymentService for diagnostics
5. Review test cases for expected behavior patterns
