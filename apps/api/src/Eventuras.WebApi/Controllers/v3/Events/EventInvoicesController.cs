using System;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Invoicing;
using Eventuras.WebApi.Controllers.v3.Invoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Eventuras.WebApi.Controllers.v3.Events;

[ApiVersion("3")]
[Authorize]
[Route("v{version:apiVersion}/events/{id:int}/invoices")]
[ApiController]
[Produces("application/json")]
public class EventInvoicesController : ControllerBase
{
    private readonly IInvoicePaymentStatusService _invoicePaymentStatusService;
    private readonly ILogger<EventInvoicesController> _logger;

    public EventInvoicesController(
        IInvoicePaymentStatusService invoicePaymentStatusService,
        ILogger<EventInvoicesController> logger)
    {
        _invoicePaymentStatusService = invoicePaymentStatusService ??
                                       throw new ArgumentNullException(nameof(invoicePaymentStatusService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("payment-status/refresh")]
    [EndpointSummary("Refresh the payment status of an event's invoices")]
    [EndpointDescription(
        "Asks the accounting system for the payment status of every invoice of the event that was sent to it, " +
        "one at a time, and updates each invoice's paid flag to match. Invoices that fail are counted and " +
        "reported with an error; they do not stop the rest. States as for a single invoice's refresh. " +
        "For admins of the event's organization, with that organization selected, and system admins.")]
    [ProducesResponseType(typeof(EventInvoicePaymentStatusDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<EventInvoicePaymentStatusDto>> RefreshPaymentStatus(int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var refresh = await _invoicePaymentStatusService.RefreshEventAsync(id, cancellationToken);
            return new EventInvoicePaymentStatusDto(refresh);
        }
        catch (InvoicingException ex)
        {
            _logger.LogWarning(ex, "Payment status refresh failed for the invoices of event {EventId}", id);
            return BadRequest(new { message = ex.Message });
        }
    }
}
