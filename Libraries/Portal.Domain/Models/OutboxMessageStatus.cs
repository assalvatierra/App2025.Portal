namespace Portal.Domain.Models
{
    public enum OutboxMessageStatus
    {
        Pending = 0,
        Failed = 1,
        Processed = 2,
        DeadLetter = 3
    }
}
