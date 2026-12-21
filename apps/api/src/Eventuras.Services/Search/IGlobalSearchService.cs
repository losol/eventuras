#nullable enable

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Services.Exceptions;

namespace Eventuras.Services.Search;

public interface IGlobalSearchService
{
    /// <summary>
    ///     Searches the groups the caller may see. Anonymous callers get public events and collections,
    ///     signed-in users also their own registrations, and admins of the current organization (or system
    ///     admins with an organization selected) that organization's events, users, registrations and orders.
    /// </summary>
    /// <exception cref="InputException">The trimmed query is shorter than two characters.</exception>
    Task<IReadOnlyList<SearchResultGroup>> SearchAsync(SearchRequest request, CancellationToken cancellationToken);
}
