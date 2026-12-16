#nullable enable
using System.Net;
using Eventuras.Services.Invoicing;

namespace Eventuras.Services.PowerOffice;

/// <summary>A PowerOffice v2 call that failed, with PowerOffice's own explanation when it gave one.</summary>
public class PowerOfficeApiException(HttpStatusCode statusCode, string message)
    : InvoicingException(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
