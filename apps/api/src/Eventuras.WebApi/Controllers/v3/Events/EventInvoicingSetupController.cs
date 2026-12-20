using System;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Invoicing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Eventuras.WebApi.Controllers.v3.Events;

[ApiVersion("3")]
[Authorize]
[Route("v{version:apiVersion}/events/{id:int}/invoicing/setup")]
[ApiController]
[Produces("application/json")]
public class EventInvoicingSetupController : ControllerBase
{
    private const string Access =
        "For admins of the event's organization, with that organization selected, and system admins.";

    private readonly IInvoicingSetupService _invoicingSetupService;
    private readonly ILogger<EventInvoicingSetupController> _logger;

    public EventInvoicingSetupController(
        IInvoicingSetupService invoicingSetupService,
        ILogger<EventInvoicingSetupController> logger)
    {
        _invoicingSetupService = invoicingSetupService ??
                                 throw new ArgumentNullException(nameof(invoicingSetupService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    [EndpointSummary("Check an event's accounting setup before invoicing")]
    [EndpointDescription(
        "Looks up the event's project and products in the organization's accounting system, as the event's " +
        "invoices would use them, and says what is missing. Writes nothing. Products are the event's products, " +
        "one per variant, with the codes invoice lines use. The project is Disabled when the organization " +
        "doesn't create projects, and Unavailable when the accounting system could not be asked (see message). " +
        "Ready is true when nothing is missing. Without an accounting system, configured is false. " + Access)]
    [ProducesResponseType(typeof(EventInvoicingSetupDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public Task<ActionResult<EventInvoicingSetupDto>> Get(int id, CancellationToken cancellationToken) =>
        RunAsync(id, () => _invoicingSetupService.GetAsync(id, cancellationToken));

    [HttpPost]
    [EndpointSummary("Create what an event's invoices need in the accounting system")]
    [EndpointDescription(
        "Creates the event's missing project (when the organization creates projects) and missing products " +
        "in the accounting system, saves the project code on the event, and returns the setup as GET does. " +
        "Existing products and projects are left as they are, so the call is safe to repeat. " + Access)]
    [ProducesResponseType(typeof(EventInvoicingSetupDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public Task<ActionResult<EventInvoicingSetupDto>> Ensure(int id, CancellationToken cancellationToken) =>
        RunAsync(id, () => _invoicingSetupService.EnsureAsync(id, cancellationToken));

    private async Task<ActionResult<EventInvoicingSetupDto>> RunAsync(int id,
        Func<Task<EventInvoicingSetup>> setup)
    {
        try
        {
            return new EventInvoicingSetupDto(await setup());
        }
        catch (InvoicingException ex)
        {
            _logger.LogWarning(ex, "Invoicing setup failed for event {EventId}", id);
            return BadRequest(new { message = ex.Message });
        }
    }
}
