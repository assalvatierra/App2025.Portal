using Portal.Application.Services.MessageBroker;
using Xunit;

namespace Portal.Tests.Services.MessageBroker;

public class MessageBrokerContractTests
{
    [Fact]
    public void BrokerMessage_DefaultConstructor_InitializesIdentityAndTimestamp()
    {
        var before = DateTime.UtcNow;

        var message = new BrokerMessage();

        var after = DateTime.UtcNow;
        Assert.NotEqual(Guid.Empty, message.Id);
        Assert.InRange(message.Timestamp, before, after);
        Assert.Equal(string.Empty, message.MessageType);
        Assert.Equal(string.Empty, message.Payload);
    }

    [Fact]
    public void BrokerMessage_ParameterizedConstructor_SetsTypeAndPayload()
    {
        var message = new BrokerMessage("ReservationVerified", "{\"id\":1}");

        Assert.Equal("ReservationVerified", message.MessageType);
        Assert.Equal("{\"id\":1}", message.Payload);
        Assert.NotEqual(Guid.Empty, message.Id);
    }
}
