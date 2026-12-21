using System;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Eventuras.Services.Search;
using Eventuras.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Eventuras.WebApi.Controllers.v3.Search;

[ApiVersion("3")]
[AllowAnonymous]
[Route("v{version:apiVersion}/search")]
[ApiController]
[Produces("application/json")]
public class SearchController : ControllerBase
{
    private readonly IGlobalSearchService _searchService;

    public SearchController(IGlobalSearchService searchService) =>
        _searchService = searchService ?? throw new ArgumentNullException(nameof(searchService));

    [HttpGet]
    [EnableRateLimiting(RateLimitingExtensions.AnonymousPolicy)]
    [EndpointSummary("Search events, collections, people, registrations and orders")]
    [EndpointDescription(
        "Matches q (trimmed, 2 to 100 characters, case-insensitive) and returns results grouped by type, " +
        "up to limit items per group. A shorter query returns 400. Groups depend on the caller: " +
        "anyone gets Event (titles of events that are not drafts or archived, upcoming first, then past) and " +
        "Collection (names of collections that are not archived), limited to the site's organization when one " +
        "is resolved. Signed-in users also get MyRegistration (their own registrations, by event title). " +
        "Admins of the current organization (Eventuras-Org-Id header, else orgId query parameter, else " +
        "hostname) and system admins with an organization selected get that organization's events including " +
        "drafts, its members (User: name, email, phone), and its Registration and Order matches (id, names, " +
        "emails, event title). Admin results never include other organizations. URLs are relative web paths. " +
        "Types limits the groups; types the caller may not see are ignored.")]
    [ProducesResponseType(typeof(SearchResultDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(429)]
    public async Task<SearchResultDto> Search([FromQuery] SearchQueryDto query,
        CancellationToken cancellationToken)
    {
        var groups = await _searchService.SearchAsync(new SearchRequest
        {
            Query = query.Q,
            Limit = query.Limit,
            Types = query.Types
        }, cancellationToken);

        return SearchResultDto.From(groups);
    }
}
