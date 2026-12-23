using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Losol.Communication.Sms.Mock;

public class MockSmsSender : ISmsSender
{
    private readonly ILogger<MockSmsSender> _logger;

    public MockSmsSender(ILogger<MockSmsSender> logger) => _logger = logger;

    public Task SendSmsAsync(string to, string body, int orgId)
    {
        _logger.LogInformation("Mock-sending SMS of {Length} characters for organization {OrgId}",
            body?.Length ?? 0, orgId);
        return Task.CompletedTask;
    }
}
