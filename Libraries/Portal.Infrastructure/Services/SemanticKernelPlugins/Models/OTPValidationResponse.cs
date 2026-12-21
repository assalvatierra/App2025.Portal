namespace Portal.Services.SemanticKernelPlugins.Models
{
    public class OTPValidationResponse
    {
        public bool Success { get; set; }
        public bool IsVerified { get; set; }
        public int ReservationId { get; set; }
        public string Message { get; set; } = string.Empty;
        public int RemainingAttempts { get; set; }
        public bool CanRetry { get; set; }
        public string NextAction { get; set; } = string.Empty;
    }
}
