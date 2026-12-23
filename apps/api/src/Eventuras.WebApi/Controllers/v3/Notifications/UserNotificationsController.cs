using System;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services;
using Eventuras.Services.Notifications;
using Eventuras.WebApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Eventuras.WebApi.Controllers.v3.Notifications;

[ApiController]
[ApiVersion("3")]
[Authorize(Policy = Constants.Auth.AdministratorRole)]
[Route("v{version:apiVersion}/users/{id:guid}/notifications")]
[Produces("application/json")]
public class UserNotificationsController(IUserNotificationService userNotificationService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List notifications sent to a user")]
    [EndpointDescription(
        "Lists e-mails and SMS sent to the user in the selected organization, newest first. " +
        "The user must be a member of the organization or have a registration on one of its events.")]
    [ProducesResponseType(typeof(PageResponseDto<UserNotificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResponseDto<UserNotificationDto>>> List(
        Guid id,
        [FromQuery] PageQueryDto query,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState.FormatErrors());
        }

        var paging = await userNotificationService.ListNotificationsForUserAsync(
            id,
            new PagingRequest(query.Offset, query.Limit),
            cancellationToken);

        return Ok(PageResponseDto<UserNotificationDto>.FromPaging(query, paging, r => new UserNotificationDto(r)));
    }
}
