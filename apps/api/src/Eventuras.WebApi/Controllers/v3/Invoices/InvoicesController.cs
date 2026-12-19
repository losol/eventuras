using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Auth;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

[ApiVersion("3")]
[Authorize]
[Route("v{version:apiVersion}/invoices")]
[ApiController]
public class InvoicesController : ControllerBase
{
    private readonly IInvoicingService _invoicingService;
    private readonly IInvoicePaymentStatusService _invoicePaymentStatusService;
    private readonly ILogger<InvoicesController> _logger;
    private readonly IOrderRetrievalService _orderRetrievalService;

    public InvoicesController(
        IInvoicingService invoicingService,
        IInvoicePaymentStatusService invoicePaymentStatusService,
        IOrderRetrievalService orderRetrievalService,
        ILogger<InvoicesController> logger)
    {
        _invoicingService = invoicingService;
        _invoicePaymentStatusService = invoicePaymentStatusService;
        _orderRetrievalService = orderRetrievalService;
        _logger = logger;
    }

    [HttpGet("{id:int}")]
    public async Task<InvoiceDto> GetInvoiceById(int id, CancellationToken cancellationToken = default)
    {
        var invoice = await _invoicingService.GetInvoiceByIdAsync(id, cancellationToken);

        return new InvoiceDto(invoice);
    }

    [HttpPost("{id:int}/payment-status/refresh")]
    [EndpointSummary("Refresh an invoice's payment status")]
    [EndpointDescription(
        "Asks the accounting system whether the invoice is sent and paid, and updates the invoice's paid flag " +
        "to match. NotSent: the draft is not invoiced yet. Unpaid: sent with an outstanding balance. " +
        "Paid: settled by a payment. Credited, WrittenOff, Reversed: settled without a payment, so not paid. " +
        "Unknown: see message. For admins of the invoice's organization, " +
        "with that organization selected, and system admins.")]
    [ProducesResponseType(typeof(InvoicePaymentStatusDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<InvoicePaymentStatusDto>> RefreshPaymentStatus(int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var refresh = await _invoicePaymentStatusService.RefreshAsync(id, cancellationToken);
            return new InvoicePaymentStatusDto(refresh);
        }
        catch (InvoicingException ex)
        {
            _logger.LogWarning(ex, "Payment status refresh failed for invoice {InvoiceId}", id);
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("preview")]
    [EndpointSummary("Preview the customer for an invoice")]
    [EndpointDescription(
        "Shows whether the payer's customer exists in the accounting system, which fields differ " +
        "from the payer in Eventuras, and whether the invoice is sent to the customer directly " +
        "(sendsDirectly, with delivery Email or Ehf) or created as a draft to approve. Writes nothing.")]
    [ProducesResponseType(typeof(InvoicePreviewDto), 200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<InvoicePreviewDto>> PreviewInvoice([FromBody] InvoiceRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var orders =
                await _orderRetrievalService.GetOrdersPopulatedByRegistrationAsync(request.OrderIds, cancellationToken);
            var preview = await _invoicingService.PreviewAsync(orders.ToArray());
            return new InvoicePreviewDto(preview);
        }
        catch (InvoicingException ex)
        {
            _logger.LogWarning(ex, "Invoice preview failed: {Message}", ex.Message);
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> CreateInvoice([FromBody] InvoiceRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var orders =
                await _orderRetrievalService.GetOrdersPopulatedByRegistrationAsync(request.OrderIds, cancellationToken);

            _logger.LogInformation("Creating invoice for {OrderCount} orders", orders.Count);
            var invoiceInfo = InvoiceInfo.CreateFromOrderList(orders);
            invoiceInfo.CustomerFieldsToUpdate = request.CustomerFieldsToUpdate?.ToHashSet();
            invoiceInfo.InvoicedBy = User.GetName() ?? User.GetEmail();
            _logger.LogDebug("Invoice info generated for {OrderCount} orders", orders.Count);

            var created = await _invoicingService.CreateInvoiceAsync(orders.ToArray(), invoiceInfo);

            return new InvoiceDto(created.Invoice, created.Feedback);
        }
        catch (InvoicingException ex)
        {
            _logger.LogWarning(ex, "Invoice creation failed: {Message}", ex.Message);
            return BadRequest(new { message = ex.Message });
        }
    }
}
