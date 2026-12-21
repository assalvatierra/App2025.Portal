using System.Threading;
using System.Threading.Tasks;

using Portal.Domain.Models;
namespace Portal.Application.Services.MessageBroker
{
    public interface IDeadLetterNotificationService
    {
        /// <summary>
        /// Notify that a message has been moved to the dead-letter state.
        /// </summary>
        Task NotifyAsync(OutboxMessage message, string? exception, CancellationToken cancellationToken = default);
    }
}

