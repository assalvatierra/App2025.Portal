using Portal.Models;

namespace Portal.Services.VectorSearch.Models
{
    /// <summary>
    /// Extension methods for VectorDbScheduleSettings used by Infrastructure-layer services.
    /// </summary>
    public static class VectorDbScheduleSettingsExtensions
    {
        /// <summary>
        /// Maps VectorDbScheduleSettings to VectorDbScheduleDto for API requests.
        /// </summary>
        /// <param name="settings">The VectorDbScheduleSettings to map</param>
        /// <returns>A VectorDbScheduleDto for API requests</returns>
        public static VectorDbScheduleDto MapToDto(this VectorDbScheduleSettings? settings)
        {
            return new VectorDbScheduleDto
            {
                NextSchedule = settings?.NextSchedule,
                IntervalValue = settings?.IntervalValue ?? 0,
                IntervalUnit = settings?.IntervalUnit
            };
        }
    }
}
