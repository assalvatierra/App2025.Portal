using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PaymentService.Abstractions;
using PaymentService.Configuration;
using PaymentService.Implementations.PayMongo;
using PaymentService.Implementations.Stripe;

namespace PaymentService;

public enum PaymentProvider
{
    Stripe,
    PayMongo
}

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentService(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StripeOptions>(configuration.GetSection(StripeOptions.SectionName));
        services.Configure<PayMongoOptions>(configuration.GetSection(PayMongoOptions.SectionName));

        services.AddHttpClient<StripePaymentGateway>()
            .AddTypedClient((httpClient, serviceProvider) =>
                new StripePaymentGateway(
                    httpClient,
                    serviceProvider.GetRequiredService<IOptions<StripeOptions>>().Value));

        services.AddHttpClient<PayMongoPaymentGateway>()
            .AddTypedClient((httpClient, serviceProvider) =>
                new PayMongoPaymentGateway(
                    httpClient,
                    serviceProvider.GetRequiredService<IOptions<PayMongoOptions>>().Value));

        services.AddTransient<Func<PaymentProvider, IPaymentGateway>>(serviceProvider => provider =>
            provider switch
            {
                PaymentProvider.Stripe => serviceProvider.GetRequiredService<StripePaymentGateway>(),
                PaymentProvider.PayMongo => serviceProvider.GetRequiredService<PayMongoPaymentGateway>(),
                _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unsupported payment provider.")
            });

        return services;
    }
}
