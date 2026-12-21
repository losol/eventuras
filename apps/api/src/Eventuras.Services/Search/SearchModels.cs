#nullable enable

using System;
using System.Collections.Generic;

namespace Eventuras.Services.Search;

public enum SearchResultType
{
    Event,
    Collection,
    MyRegistration,
    User,
    Registration,
    Order
}

public class SearchRequest
{
    public const int MinQueryLength = 2;
    public const int MaxQueryLength = 100;
    public const int DefaultLimit = 5;
    public const int MaxLimit = 20;

    public string Query { get; init; } = "";

    /// <summary>Items per group.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Only these groups. Empty means all the caller may see.</summary>
    public IReadOnlyCollection<SearchResultType> Types { get; init; } = Array.Empty<SearchResultType>();
}

public record SearchResultItem(
    SearchResultType Type,
    string Id,
    Guid? Uuid,
    string Title,
    string? Subtitle,
    string? PublicUrl,
    string? AdminUrl);

public record SearchResultGroup(
    SearchResultType Type,
    int Total,
    IReadOnlyList<SearchResultItem> Items);
