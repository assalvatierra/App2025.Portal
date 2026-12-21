
MyBookingSystem.sln
│
├── MyBookingSystem.Web
│   ├── Controllers
│   ├── Views
│   └── wwwroot
│
├── MyBookingSystem.Application
│   ├── Abstractions
│   │   ├── IUnitOfWork.cs
│   │   ├── IDateTimeProvider.cs
│   │   ├── ICurrentUser.cs
│   │   ├── IEmailService.cs
│   │   └── ICacheService.cs
│   │
│   ├── Reservations
│   │   ├── Commands
│   │   │   ├── CreateReservation
│   │   │   │   ├── CreateReservationCommand.cs
│   │   │   │   ├── CreateReservationHandler.cs
│   │   │   │   └── CreateReservationValidator.cs
│   │   │   ├── CancelReservation
│   │   │   └── RescheduleReservation
│   │   ├── Queries
│   │   │   ├── GetReservationById
│   │   │   └── GetReservationsByCustomer
│   │   ├── Dtos
│   │   │   └── ReservationDto.cs
│   │   └── IReservationRepository.cs
│   │
│   ├── Customers
│   │   ├── Commands
│   │   │   ├── RegisterCustomer
│   │   │   └── UpdateCustomer
│   │   ├── Queries
│   │   │   ├── GetCustomerById
│   │   │   └── SearchCustomers
│   │   ├── Dtos
│   │   │   └── CustomerDto.cs
│   │   └── ICustomerRepository.cs
│   │
│   ├── Payments
│   │   ├── Commands
│   │   │   ├── PayReservation
│   │   │   │   ├── PayReservationCommand.cs
│   │   │   │   └── PayReservationHandler.cs
│   │   │   └── RefundPayment
│   │   ├── Queries
│   │   │   └── GetPaymentsByReservation
│   │   ├── Dtos
│   │   │   └── PaymentDto.cs
│   │   └── IPaymentRepository.cs
│   │
│   ├── Common
│   │   ├── Result.cs
│   │   ├── Exceptions
│   │   ├── Behaviors
│   │   └── Mappings
│   │
│   └── DependencyInjection.cs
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