using System;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Services.Certificates;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eventuras.WebApi.Controllers.v3.Registrations;

[Authorize]
[ApiController]
[Route("v3/registrations/{id}/certificate")]
public class RegistrationCertificateController : ControllerBase
{
    private readonly ICertificateDeliveryService _certificateDeliveryService;
    private readonly IRegistrationRetrievalService _registrationRetrievalService;

    public RegistrationCertificateController(
        IRegistrationRetrievalService registrationRetrievalService,
        ICertificateDeliveryService certificateDeliveryService)
    {
        _registrationRetrievalService = registrationRetrievalService ?? throw
            new ArgumentNullException(nameof(registrationRetrievalService));

        _certificateDeliveryService = certificateDeliveryService ?? throw
            new ArgumentNullException(nameof(certificateDeliveryService));
    }

    [HttpPost("send")]
    public async Task<IActionResult> Send(int id, CancellationToken cancellationToken)
    {
        var reg = await _registrationRetrievalService.GetRegistrationByIdAsync(id,
            RegistrationRetrievalOptions.ForCertificateRendering,
            cancellationToken);

        if (!reg.CertificateId.HasValue)
        {
            return NotFound($"Registration {id} doesn't have certificate issued");
        }

        await _certificateDeliveryService
            .QueueCertificateForDeliveryAsync(reg.CertificateId.Value, cancellationToken);

        return Ok();
    }
}
