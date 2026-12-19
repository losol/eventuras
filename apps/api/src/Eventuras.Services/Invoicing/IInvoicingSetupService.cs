#nullable enable

using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.Invoicing;

public interface IInvoicingSetupService
{
    /// <summary>
    ///     The event's project and products in the accounting system, as invoicing the event would need them.
    ///     Writes nothing. For admins of the event's organization, with that organization selected, and system admins.
    /// </summary>
    /// <exception cref="Exceptions.NotFoundException">No event with the id.</exception>
    /// <exception cref="Exceptions.NotAccessibleException">Not an admin of the event's organization.</exception>
    /// <exception cref="InvoicingException">The organization isn't selected, or the accounting system failed.</exception>
    Task<EventInvoicingSetup> GetAsync(int eventId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Creates the missing project (when the organization creates projects) and products, saves the project
    ///     code on the event and returns the setup after. Safe to repeat. Access as for <see cref="GetAsync" />.
    /// </summary>
    Task<EventInvoicingSetup> EnsureAsync(int eventId, CancellationToken cancellationToken = default);
}
