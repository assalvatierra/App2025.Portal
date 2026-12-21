using System.ComponentModel;

namespace Portal.Services.SemanticKernelPlugins.Models
{
    public class ReservationPluginRequest
    {
        [Description("Reservation transaction type such as Reservation, Booking, or Inquiry")]
        public string TransactionType { get; set; } = "Reservation";

        [Description("Optional product or item identifier to associate with the reservation")]
        public int? PortalItemId { get; set; }

        [Description("Customer full name")]
        public string CustomerName { get; set; } = string.Empty;

        [Description("Customer mobile or contact number")]
        public string? ContactNo { get; set; }

        [Description("Customer email where OTP will be sent")]
        public string ContactEmail { get; set; } = string.Empty;

        [Description("Additional reservation details serialized as JSON")]
        public string JsonData { get; set; } = "{}";
    }
}
