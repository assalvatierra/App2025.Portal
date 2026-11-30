namespace Portal.Models
{
    public class ReservationAdditionalInfo_accommodation
    {
        public DateTime? CheckInDate { get; set; }

        public string? CheckInTime { get; set; }

        public DateTime? CheckOutDate { get; set; }

        public string? CheckOutTime { get; set; }

        public int? NumberOfRooms { get; set; }

        public int? NumberOfGuests { get; set; }

        public string? SpecialRequests { get; set; }
    }
}
