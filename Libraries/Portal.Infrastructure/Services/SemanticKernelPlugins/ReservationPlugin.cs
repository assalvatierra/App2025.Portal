using Portal.Domain.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.SemanticKernel;
using Portal.DBServices;
using Portal.Models;
using Portal.Services.SemanticKernelPlugins.Models;
using System.ComponentModel;
using System.Text.Json;

namespace Portal.Services.SemanticKernelPlugins
{
    /// <summary>
    /// Semantic Kernel plugin that supports AI-driven reservation workflows with OTP verification.
    /// </summary>
    public class ReservationPlugin
    {
        private readonly IPortalReservationService _portalReservationService;
        private readonly IReservationService _reservationService;
        private readonly IPortalConfigurationService _portalConfigurationService;
        private readonly IMemoryCache _memoryCache;
        private readonly IPortalItemService _portalItemService;

        public ReservationPlugin(
            IPortalReservationService portalReservationService,
            IReservationService reservationService,
            IPortalConfigurationService portalConfigurationService,
            IMemoryCache memoryCache,
            IPortalItemService portalItemService)
        {
            _portalReservationService = portalReservationService;
            _reservationService = reservationService;
            _portalConfigurationService = portalConfigurationService;
            _memoryCache = memoryCache;
            _portalItemService = portalItemService;
        }

        private static string GetOtpKey(int reservationId) => $"ReservationOtp_{reservationId}";
        private static string GetOtpAttemptsKey(int reservationId) => $"ReservationOtpAttempts_{reservationId}";

        private static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            {
                return "***";
            }

            string[] parts = email.Split('@');
            string name = parts[0];
            string domain = parts[1];

            if (name.Length <= 2)
            {
                return $"{name[0]}***@{domain}";
            }

            return $"{name[0]}***{name[^1]}@{domain}";
        }

        private async Task<(int timeoutSeconds, int maxAttempts)> GetOtpConfigAsync()
        {
            int timeoutSeconds = 300;
            int maxAttempts = 3;

            var config = await _portalConfigurationService.GetPortalConfigurationByNameAsync("Reservation");
            if (config != null && config.Any())
            {
                string? jsonsetting = config.First().Settings;
                var settings = JsonSerializer.Deserialize<InternalEmailNotificationJsonModel>(jsonsetting ?? "");

                if (int.TryParse(settings?.OtpTimeout, out int configuredTimeout) && configuredTimeout > 0)
                {
                    timeoutSeconds = configuredTimeout;
                }

                if (int.TryParse(settings?.OtpMaxAttempts, out int configuredMaxAttempts) && configuredMaxAttempts > 0)
                {
                    maxAttempts = configuredMaxAttempts;
                }
            }

            return (timeoutSeconds, maxAttempts);
        }

        /// <summary>
        /// Creates a new reservation record and returns workflow guidance indicating OTP is required.
        /// Supports flexible reservation types with schema-agnostic JSON data storage.
        /// </summary>
        [KernelFunction("create_reservation")]
        [Description("Creates a new reservation and returns the reservation id. OTP validation is required as the next step.")]
        public async Task<string> CreateReservation(
            [Description("Customer full name")] string customerName,
            [Description("Customer email where OTP will be sent")] string contactEmail,
            [Description("Optional customer contact number")] string? contactNo = null,
            [Description("Required portal item id. " +
            "MUST call get_available_items_by_category first to discover products. " +
            "DO NOT proceed with create_reservation if this is null. " +
            "Do not assume a value. User should choose the item. Guide user to select the appropriate item.")] int? portalItemId = null,
            [Description("Reservation transaction type. Examples: CarRental, CampingBooking, HotelReservation, TourBooking, BoatRental, etc.")] string transactionType = "Reservation",
            [Description("Flexible JSON data for reservation details. Schema varies by transactionType. " +
                "CAR_RENTAL: {PickupLocation, PickupDate, PickupTime, DestinationArea, NumberOfDays, CalculatedCost, BaseCurrency}. Note for CAR_RENTAL: CalculatedCost is number of days * base rate. And add additional 1,000 per per night to base rate for out of town trips(pickup or destination)." +
                "CAMPING: {CheckInDate, CheckOutDate, CampingSpot, NumberOfGuests, TentType, Amenities, TotalCost, Currency}. " +
                "HOTEL: {CheckInDate, CheckOutDate, RoomType, NumberOfRooms, NumberOfGuests, SpecialRequests, TotalCost, Currency}. " +
                "TOUR: {TourName, TourDate, Duration, NumberOfPeople, Destination, PickupLocation, TotalCost, Currency}. " +
                "BOAT_RENTAL: {BoatType, DeparturePoint, Destination, PickupDate, PickupTime, NumberOfPeople, Duration, TotalCost, Currency}. " +
                "Provide all relevant fields as a JSON string for the specific transaction type.")] string? jsonData = null)
        {
            if (string.IsNullOrWhiteSpace(customerName) || string.IsNullOrWhiteSpace(contactEmail))
            {
                var invalidResponse = new ReservationPluginResponse
                {
                    Success = false,
                    Message = "Customer name and contact email are required.",
                    OtpRequired = false,
                    NextAction = "Provide customerName and contactEmail, then call create_reservation again."
                };

                return JsonSerializer.Serialize(invalidResponse);
            }

            if (!portalItemId.HasValue || portalItemId.Value <= 0)
            {
                var noItemResponse = new ReservationPluginResponse
                {
                    Success = false,
                    Message = "Portal Item ID is required to create a reservation. User must select an item first.",
                    OtpRequired = false,
                    NextAction = "Call get_available_items_by_category to show available products, then get_item_by_id to confirm selection, then create_reservation with the portalItemId."
                };

                return JsonSerializer.Serialize(noItemResponse);
            }

            var reservation = new PortalReservation
            {
                TransactionType = string.IsNullOrWhiteSpace(transactionType) ? "Reservation" : transactionType,
                PortalItemId = portalItemId,
                CustomerName = customerName,
                ContactNo = contactNo,
                ContactEmail = contactEmail,
                DateReceived = DateTime.Now,
                JsonData = string.IsNullOrWhiteSpace(jsonData) ? "{}" : jsonData,
                Status = "New"
            };

            var addedReservation = await _portalReservationService.AddAsync(reservation);
            if (addedReservation == null)
            {
                var failedResponse = new ReservationPluginResponse
                {
                    Success = false,
                    Message = "Failed to create reservation.",
                    OtpRequired = false,
                    NextAction = "Retry create_reservation."
                };

                return JsonSerializer.Serialize(failedResponse);
            }

            var successResponse = new ReservationPluginResponse
            {
                Success = true,
                ReservationId = addedReservation.Id,
                Message = "Reservation created successfully.",
                OtpRequired = true,
                MaskedEmail = MaskEmail(addedReservation.ContactEmail),
                NextAction = "Call generate_otp with the reservationId, ask the user for OTP, then call validate_reservation_otp."
            };

            return JsonSerializer.Serialize(successResponse);
        }

        /// <summary>
        /// Generates an OTP for a reservation, stores it in in-memory cache, and sends it via email.
        /// </summary>
        [KernelFunction("generate_otp")]
        [Description("Generates and sends OTP to the reservation email. This is required before OTP validation.")]
        public async Task<string> GenerateOTP(
            [Description("Reservation id returned by create_reservation")] int reservationId)
        {
            var reservation = await _portalReservationService.GetByIdAsync(reservationId);
            if (reservation == null)
            {
                var notFoundResponse = new ReservationPluginResponse
                {
                    Success = false,
                    ReservationId = reservationId,
                    Message = "Reservation not found.",
                    OtpRequired = false,
                    NextAction = "Create a reservation first."
                };

                return JsonSerializer.Serialize(notFoundResponse);
            }

            if (string.Equals(reservation.Status, "Verified", StringComparison.OrdinalIgnoreCase))
            {
                var alreadyVerifiedResponse = new ReservationPluginResponse
                {
                    Success = false,
                    ReservationId = reservationId,
                    Message = "Reservation is already verified.",
                    OtpRequired = false,
                    MaskedEmail = MaskEmail(reservation.ContactEmail),
                    NextAction = "No OTP is needed."
                };

                return JsonSerializer.Serialize(alreadyVerifiedResponse);
            }

            var otp = await _reservationService.GenerateOTP();
            if (string.IsNullOrWhiteSpace(otp))
            {
                var failedOtpResponse = new ReservationPluginResponse
                {
                    Success = false,
                    ReservationId = reservationId,
                    Message = "Failed to generate OTP.",
                    OtpRequired = true,
                    NextAction = "Retry generate_otp."
                };

                return JsonSerializer.Serialize(failedOtpResponse);
            }

            var (timeoutSeconds, _) = await GetOtpConfigAsync();
            _memoryCache.Set(GetOtpKey(reservationId), otp, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(timeoutSeconds)
            });

            _memoryCache.Remove(GetOtpAttemptsKey(reservationId));

            await _reservationService.SendCustomerOTP(reservation, otp);

            var response = new ReservationPluginResponse
            {
                Success = true,
                ReservationId = reservationId,
                Message = "OTP sent successfully.",
                OtpRequired = true,
                MaskedEmail = MaskEmail(reservation.ContactEmail),
                NextAction = "Ask the user for OTP and call validate_reservation_otp with reservationId and otp."
            };

            return JsonSerializer.Serialize(response);
        }

        /// <summary>
        /// Validates a user-provided OTP and updates reservation status to Verified or Discarded.
        /// </summary>
        [KernelFunction("validate_reservation_otp")]
        [Description("Validates OTP for a reservation. Marks reservation as Verified when OTP is correct.")]
        public async Task<string> ValidateReservationOTP(
            [Description("Reservation id returned by create_reservation")] int reservationId,
            [Description("OTP entered by the user")] string otp)
        {
            var reservation = await _portalReservationService.GetByIdAsync(reservationId);
            if (reservation == null)
            {
                var notFoundResponse = new OTPValidationResponse
                {
                    Success = false,
                    IsVerified = false,
                    ReservationId = reservationId,
                    Message = "Reservation not found.",
                    RemainingAttempts = 0,
                    CanRetry = false,
                    NextAction = "Create a reservation first."
                };

                return JsonSerializer.Serialize(notFoundResponse);
            }

            if (string.Equals(reservation.Status, "Verified", StringComparison.OrdinalIgnoreCase))
            {
                var alreadyVerifiedResponse = new OTPValidationResponse
                {
                    Success = true,
                    IsVerified = true,
                    ReservationId = reservationId,
                    Message = "Reservation is already verified.",
                    RemainingAttempts = 0,
                    CanRetry = false,
                    NextAction = "No further OTP validation is needed."
                };

                return JsonSerializer.Serialize(alreadyVerifiedResponse);
            }

            var (timeoutSeconds, maxAttempts) = await GetOtpConfigAsync();
            string otpKey = GetOtpKey(reservationId);
            string attemptsKey = GetOtpAttemptsKey(reservationId);

            if (!_memoryCache.TryGetValue<string>(otpKey, out var cachedOtp) || string.IsNullOrWhiteSpace(cachedOtp))
            {
                var expiredResponse = new OTPValidationResponse
                {
                    Success = false,
                    IsVerified = false,
                    ReservationId = reservationId,
                    Message = "OTP is missing or expired.",
                    RemainingAttempts = maxAttempts,
                    CanRetry = false,
                    NextAction = "Call generate_otp again, then request OTP input from the user."
                };

                return JsonSerializer.Serialize(expiredResponse);
            }

            int attempts = 0;
            if (_memoryCache.TryGetValue<int>(attemptsKey, out var cachedAttempts))
            {
                attempts = cachedAttempts;
            }

            if (attempts >= maxAttempts)
            {
                reservation.Status = "Discarded";
                await _portalReservationService.UpdateAsync(reservation);
                _memoryCache.Remove(otpKey);
                _memoryCache.Remove(attemptsKey);

                var maxAttemptsResponse = new OTPValidationResponse
                {
                    Success = false,
                    IsVerified = false,
                    ReservationId = reservationId,
                    Message = $"Maximum OTP attempts ({maxAttempts}) exceeded. Reservation has been discarded.",
                    RemainingAttempts = 0,
                    CanRetry = false,
                    NextAction = "Create a new reservation if the user still wants to proceed."
                };

                return JsonSerializer.Serialize(maxAttemptsResponse);
            }

            if (string.Equals(cachedOtp, otp?.Trim(), StringComparison.Ordinal))
            {
                reservation.Status = "Verified";
                await _portalReservationService.UpdateAsync(reservation);
                await _reservationService.SendCustomerNotification(reservation);

                _memoryCache.Remove(otpKey);
                _memoryCache.Remove(attemptsKey);

                var successResponse = new OTPValidationResponse
                {
                    Success = true,
                    IsVerified = true,
                    ReservationId = reservationId,
                    Message = "OTP validated successfully. Reservation is now verified.",
                    RemainingAttempts = 0,
                    CanRetry = false,
                    NextAction = "Inform the user that reservation verification is complete."
                };

                return JsonSerializer.Serialize(successResponse);
            }

            attempts++;
            _memoryCache.Set(attemptsKey, attempts, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(timeoutSeconds)
            });

            int remainingAttempts = Math.Max(0, maxAttempts - attempts);
            if (remainingAttempts == 0)
            {
                reservation.Status = "Discarded";
                await _portalReservationService.UpdateAsync(reservation);
                _memoryCache.Remove(otpKey);
                _memoryCache.Remove(attemptsKey);

                var discardedResponse = new OTPValidationResponse
                {
                    Success = false,
                    IsVerified = false,
                    ReservationId = reservationId,
                    Message = $"Maximum OTP attempts ({maxAttempts}) exceeded. Reservation has been discarded.",
                    RemainingAttempts = 0,
                    CanRetry = false,
                    NextAction = "Create a new reservation if the user still wants to proceed."
                };

                return JsonSerializer.Serialize(discardedResponse);
            }

            var invalidResponse = new OTPValidationResponse
            {
                Success = false,
                IsVerified = false,
                ReservationId = reservationId,
                Message = "Invalid OTP.",
                RemainingAttempts = remainingAttempts,
                CanRetry = true,
                NextAction = "Ask the user for OTP again and call validate_reservation_otp."
            };

            return JsonSerializer.Serialize(invalidResponse);
        }

        [KernelFunction("get_available_items_by_category")]
        [Description("Retrieve available portal items by category and optional type. Call this first to help the user discover and select an appropriate item for their reservation.")]
        public async Task<string> GetAvailableItemsByCategory(
            [Description("Item category (e.g., 'Vehicles', 'Accommodations', 'Activities')")] string category,
            [Description("Optional item type to narrow results")] string? type = null)
        {
            try
            {
                var items = await _portalItemService.GetItemsByCategory(category, type);

                if (items == null || items.Count == 0)
                {
                    return JsonSerializer.Serialize(new
                    {
                        Success = false,
                        Message = $"No items found for category '{category}'" + (string.IsNullOrEmpty(type) ? "" : $" and type '{type}'"),
                        Items = new List<object>()
                    });
                }

                var itemsList = items.Select(item => new
                {
                    PortalItemId = item.PortalItem?.Id ?? 0,
                    Name = item.PortalItem?.Name ?? "Unknown",
                    Title = item.Title,
                    Description = item.Description,
                    ImageUrl = item.ImageUrl
                }).Where(i => i.PortalItemId > 0).ToList();

                return JsonSerializer.Serialize(new
                {
                    Success = true,
                    Category = category,
                    Type = type,
                    Count = itemsList.Count,
                    Items = itemsList,
                    NextAction = "User should select one item. Call get_item_by_id with the chosen PortalItemId to verify details, then create_reservation."
                });
            }
            catch (Exception ex)
            {
                return JsonSerializer.Serialize(new
                {
                    Success = false,
                    Message = $"Error retrieving items: {ex.Message}"
                });
            }
        }

        [KernelFunction("get_item_by_id")]
        [Description("Retrieve detailed information about a specific portal item by ID. Call this to verify item details before creating a reservation.")]
        public async Task<string> GetItemById(
            [Description("The portal item ID to retrieve")] int portalItemId)
        {
            if (portalItemId <= 0)
            {
                return JsonSerializer.Serialize(new
                {
                    Success = false,
                    Message = "Invalid portal item ID. Must be greater than 0."
                });
            }

            try
            {
                var item = await _portalItemService.GetByIdAsync(portalItemId);

                if (item == null)
                {
                    return JsonSerializer.Serialize(new
                    {
                        Success = false,
                        Message = $"Portal item with ID {portalItemId} not found."
                    });
                }

                return JsonSerializer.Serialize(new
                {
                    Success = true,
                    PortalItemId = item.Id,
                    Name = item.Name,
                    Description = item.Description,
                    Message = "Item verified. Ready to create reservation with this item.",
                    NextAction = "Call create_reservation with portalItemId=" + item.Id
                });
            }
            catch (Exception ex)
            {
                return JsonSerializer.Serialize(new
                {
                    Success = false,
                    Message = $"Error retrieving item: {ex.Message}"
                });
            }
        }
    }
}
