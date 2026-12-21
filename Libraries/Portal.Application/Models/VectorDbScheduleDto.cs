namespace Portal.Models
{
    // DTO used by VectorDB scheduling endpoints
    public class VectorDbScheduleDto
    {
        public DateTime? NextSchedule { get; set; }
        public int IntervalValue { get; set; }
        public string? IntervalUnit { get; set; }
    }
}
