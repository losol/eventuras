#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Eventuras.Services.Search;

namespace Eventuras.WebApi.Controllers.v3.Search;

public record SearchResultDto(IReadOnlyList<SearchResultGroupDto> Groups)
{
    public static SearchResultDto From(IEnumerable<SearchResultGroup> groups) =>
        new(groups.Select(SearchResultGroupDto.From).ToList());
}

/// <param name="Total">All matches in the group, which may be more than the items returned.</param>
public record SearchResultGroupDto(SearchResultType Type, int Total, IReadOnlyList<SearchResultItemDto> Items)
{
    public static SearchResultGroupDto From(SearchResultGroup group) =>
        new(group.Type, group.Total, group.Items.Select(SearchResultItemDto.From).ToList());
}

/// <param name="Id">The id the web routes use: an int for most types, the user id for users.</param>
/// <param name="PublicUrl">Relative path to the public or personal page, if there is one.</param>
/// <param name="AdminUrl">Relative path to the admin page, for admins only.</param>
public record SearchResultItemDto(
    SearchResultType Type,
    string Id,
    Guid? Uuid,
    string Title,
    string? Subtitle,
    string? PublicUrl,
    string? AdminUrl)
{
    public static SearchResultItemDto From(SearchResultItem item) =>
        new(item.Type, item.Id, item.Uuid, item.Title, item.Subtitle, item.PublicUrl, item.AdminUrl);
}
