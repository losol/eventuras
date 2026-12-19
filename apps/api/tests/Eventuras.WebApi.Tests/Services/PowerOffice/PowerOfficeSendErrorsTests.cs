#nullable enable

using Eventuras.Services.PowerOffice;
using Xunit;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficeSendErrorsTests
{
    [Theory]
    [InlineData("Send request error(s) Email address is not valid.", PowerOfficeSendError.InvalidEmail)]
    [InlineData("ABC AS no longer support the receival of EHF invoice", PowerOfficeSendError.EhfReceiverUnavailable)]
    [InlineData("Customer is not registered as EHF receiver", PowerOfficeSendError.EhfReceiverUnavailable)]
    [InlineData("Missing organization number", PowerOfficeSendError.MissingOrganizationNumber)]
    [InlineData("Something else went wrong", PowerOfficeSendError.Unknown)]
    [InlineData(null, PowerOfficeSendError.Unknown)]
    public void Should_Classify_Known_Send_Errors(string? reason, PowerOfficeSendError expected) =>
        Assert.Equal(expected, PowerOfficeSendErrors.Classify(reason));
}
