using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Losol.Communication.Email.Mock;

public class MockEmailSender : AbstractEmailSender
{
    private readonly ILogger<MockEmailSender> _logger;

    public MockEmailSender(ILogger<MockEmailSender> logger) => _logger = logger;

    protected override Task SendEmailInternalAsync(EmailModel emailModel)
    {
        _logger.LogInformation("Mock-sending email to {RecipientCount} recipients",
            emailModel.Recipients?.Length ?? 0);
        return Task.CompletedTask;
    }
}
