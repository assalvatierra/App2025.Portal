using Portal.Domain.Models;

namespace Portal.Models
{
    public class ReservationFormViewModel
    {
        public PortalReservation Reservation { get; set; } = new();
        public ReservationAdditionalInfo ReservationAdditionalInfo { get; set; } = new();
        public ReservationAdditionalInfo_accommodation ReservationAdditionalInfo_accommodation { get; set; } = new();
        public ItemDto? Item { get; set; }
    }
}
