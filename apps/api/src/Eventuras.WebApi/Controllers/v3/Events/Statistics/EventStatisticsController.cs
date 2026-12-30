using System;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Services;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Eventuras.WebApi.Controllers.v3.Events.Statistics;

[Authorize(Roles = Roles.Admin)]
[Route("v3/events/{eventId}/")]
[ApiController]
public class EventStatisticsController : ControllerBase
{
    private readonly ILogger<EventStatisticsController> _logger;
    private readonly IRegistrationRetrievalService _registrationRetrievalService;

    public EventStatisticsController(
        IRegistrationRetrievalService registrationRetrievalService,
        ILogger<EventStatisticsController> logger)
    {
        _registrationRetrievalService = registrationRetrievalService ?? throw
            new ArgumentNullException(nameof(registrationRetrievalService));

        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("statistics")]
    [ProducesResponseType(typeof(EventStatisticsDto), 200)]
    [EndpointSummary("Event statistics")]
    [EndpointDescription("Returns a summary of the registrations for the event.")]
    public async Task<ActionResult<EventStatisticsDto>> GetEventStatistics(int eventId,
        CancellationToken cancellationToken)
    {
        var registrationStatistics =
            await _registrationRetrievalService.GetRegistrationStatisticsAsync(eventId, cancellationToken);
        return Ok(registrationStatistics);
    }
}
