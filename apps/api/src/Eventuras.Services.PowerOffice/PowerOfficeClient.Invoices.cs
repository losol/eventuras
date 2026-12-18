#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.PowerOffice;

public partial class PowerOfficeClient
{
    /// <summary>The outgoing invoice with this id, or null if none is sent with it yet.</summary>
    public async Task<PowerOfficeOutgoingInvoice?> FindOutgoingInvoiceAsync(Guid id,
        CancellationToken cancellationToken = default)
    {
        var invoices = await GetListAsync<PowerOfficeOutgoingInvoice>($"OutgoingInvoices?invoiceIds={id}",
            cancellationToken);
        return invoices.FirstOrDefault(i => i.Id == id);
    }

    /// <summary>All customer ledger entries in the match, the invoice's own entry included.</summary>
    public Task<List<PowerOfficeLedgerEntry>> GetLedgerEntriesByMatchIdAsync(long matchId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PowerOfficeLedgerEntry>($"Customerledger/EntriesByMatchId?matchId={matchId}", cancellationToken);

    /// <summary>Whether the sales order is sent, or null if there is no sales order or invoice with the id.</summary>
    public async Task<PowerOfficeSentState?> GetSentStateAsync(Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var states = await GetListAsync<PowerOfficeSentState>($"SalesOrders/SentState?id={salesOrderId}",
                cancellationToken);
            return states.FirstOrDefault(s => s.Id == salesOrderId);
        }
        catch (PowerOfficeApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
