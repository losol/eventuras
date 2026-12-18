using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Events;
using Eventuras.Services.Registrations;
using Eventuras.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Controllers.v3.Events;

[ApiVersion("3")]
[Route("v{version:apiVersion}/events/{eventId:int}/payment-methods")]
[ApiController]
[Produces("application/json")]
public class EventPaymentMethodsController : ControllerBase
{
    private readonly IEventInfoAccessControlService _eventAccess;
    private readonly IEventInfoRetrievalService _events;
    private readonly IEventPaymentMethodService _paymentMethods;

    public EventPaymentMethodsController(
        IEventInfoRetrievalService events,
        IEventInfoAccessControlService eventAccess,
        IEventPaymentMethodService paymentMethods)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _eventAccess = eventAccess ?? throw new ArgumentNullException(nameof(eventAccess));
        _paymentMethods = paymentMethods ?? throw new ArgumentNullException(nameof(paymentMethods));
    }

    [HttpGet]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AnonymousPolicy)]
    [EndpointSummary("List the payment methods a registration for the event may use")]
    [EndpointDescription("Returns the active payment methods of the event's organization, ordered by provider. Admin-only methods are included only for a SystemAdmin or an Admin member of that organization. An organization without methods of its own falls back to the global ones.")]
    [ProducesResponseType(typeof(PaymentMethodOptionDto[]), 200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<PaymentMethodOptionDto[]> List(int eventId, CancellationToken cancellationToken)
    {
        var eventInfo = await _events.GetEventInfoByIdAsync(eventId, cancellationToken);
        await _eventAccess.CheckEventReadAccessAsync(eventInfo, cancellationToken);

        var options = await _paymentMethods.ListSelectableAsync(eventInfo, cancellationToken);
        return options.Select(o => new PaymentMethodOptionDto(o)).ToArray();
    }
}

public class PaymentMethodOptionDto
{
    public PaymentMethodOptionDto(PaymentMethodOption option)
    {
        Provider = option.Provider;
        Type = option.Type;
        Name = option.Name;
        AdminOnly = option.AdminOnly;
        IsDefault = option.IsDefault;
    }

    public PaymentProvider Provider { get; }

    public PaymentProviderType Type { get; }

    public string Name { get; }

    public bool AdminOnly { get; }

    /// <summary>What a new registration gets when none is chosen.</summary>
    public bool IsDefault { get; }
}
