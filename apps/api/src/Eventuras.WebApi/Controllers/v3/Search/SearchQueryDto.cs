#nullable enable

using System;
using System.ComponentModel.DataAnnotations;
using Eventuras.Services.Search;

namespace Eventuras.WebApi.Controllers.v3.Search;

public class SearchQueryDto
{
    /// <summary>Text to search for. Trimmed; at least 2 characters.</summary>
    [Required]
    [StringLength(SearchRequest.MaxQueryLength)]
    public string Q { get; init; } = "";

    /// <summary>Items per group, 1 to 20. Defaults to 5.</summary>
    [Range(1, SearchRequest.MaxLimit)]
    public int Limit { get; init; } = SearchRequest.DefaultLimit;

    /// <summary>Only these groups, e.g. types=Event&amp;types=Order. Defaults to all the caller may see.</summary>
    public SearchResultType[] Types { get; init; } = Array.Empty<SearchResultType>();
}
