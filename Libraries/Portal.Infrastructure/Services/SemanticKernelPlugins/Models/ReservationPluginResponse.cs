namespace Portal.Services.SemanticKernelPlugins.Models
{
    public class ReservationPluginResponse
    {
        public bool Success { get; set; }
        public int ReservationId { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool OtpRequired { get; set; }
        public string? MaskedEmail { get; set; }
        public string NextAction { get; set; } = string.Empty;
    }
}
