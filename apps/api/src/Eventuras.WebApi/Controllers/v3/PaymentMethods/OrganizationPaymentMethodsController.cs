using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Controllers.v3.PaymentMethods;

[ApiVersion("3")]
[Authorize(Policy = Constants.Auth.AdministratorRole)]
[Route("v{version:apiVersion}/organization-payment-methods")]
[ApiController]
[Produces("application/json")]
public class OrganizationPaymentMethodsController : ControllerBase
{
    private readonly ICurrentOrganizationAccessorService _currentOrganization;
    private readonly IOrganizationPaymentMethodService _paymentMethods;

    public OrganizationPaymentMethodsController(
        IOrganizationPaymentMethodService paymentMethods,
        ICurrentOrganizationAccessorService currentOrganization)
    {
        _paymentMethods = paymentMethods ?? throw new ArgumentNullException(nameof(paymentMethods));
        _currentOrganization = currentOrganization ?? throw new ArgumentNullException(nameof(currentOrganization));
    }

    [HttpGet]
    [EndpointSummary("List the current organization's payment methods")]
    [EndpointDescription("Returns every payment method the current organization (resolved from the Eventuras-Org-Id header, else the orgId query parameter, else the request hostname) has, active or not, ordered by provider. Requires the caller to be SystemAdmin or an Admin member of the organization.")]
    [ProducesResponseType(typeof(OrganizationPaymentMethodDto[]), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    public async Task<OrganizationPaymentMethodDto[]> List(CancellationToken cancellationToken)
    {
        var org = await _currentOrganization.RequireCurrentOrganizationAsync(cancellationToken: cancellationToken);
        var methods = await _paymentMethods.ListAsync(org, cancellationToken);
        return methods.Select(m => new OrganizationPaymentMethodDto(m)).ToArray();
    }

    [HttpPut("{provider}")]
    [EndpointSummary("Update one of the current organization's payment methods")]
    [EndpointDescription("Sets whether the method is active, admin-only and the default. Making it the default unsets the previous one; the default must be active. Requires the caller to be SystemAdmin or an Admin member of the organization.")]
    [ProducesResponseType(typeof(OrganizationPaymentMethodDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<OrganizationPaymentMethodDto>> Update(
        PaymentProvider provider,
        [FromBody] OrganizationPaymentMethodFormDto dto,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState.FormatErrors());
        }

        var org = await _currentOrganization.RequireCurrentOrganizationAsync(cancellationToken: cancellationToken);
        var method = await _paymentMethods.UpdateAsync(org, provider, dto.ToUpdate(), cancellationToken);
        return Ok(new OrganizationPaymentMethodDto(method));
    }
}
