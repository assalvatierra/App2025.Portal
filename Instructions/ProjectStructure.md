
MyBookingSystem.sln
│
├── MyBookingSystem.Web
│   ├── Controllers
│   ├── Views
│   └── wwwroot
│
├── MyBookingSystem.Application
│   ├── Reservations
│   ├── Customers
│   └── Payments
│
├── MyBookingSystem.Domain
│   ├── Reservations
│   ├── Customers
│   └── Payments
│
├── MyBookingSystem.Infrastructure
│   ├── Persistence
│   └── Repositories
│
├── MyBookingSystem.Payment
│   ├── Abstractions
│   │   ├── IPaymentGateway.cs
│   │   └── PaymentResult.cs
│   │
│   ├── Providers
│   │   ├── StripePaymentGateway.cs
│   │   └── PayPalPaymentGateway.cs
│   │
│   └── Configuration
│
└── MyBookingSystem.Tests
    ├── UnitTests
    └── IntegrationTests