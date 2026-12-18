#nullable enable
using System;
using System.Globalization;
using System.Net;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Projects;

namespace Eventuras.Services.PowerOffice;

/// <summary>PowerOffice projects behind the generic project store, keyed by project code.</summary>
internal sealed class PowerOfficeProjectStore(PowerOfficeClient client) : IAccountingProjectStore
{
    public async Task<AccountingProject?> FindAsync(string code)
    {
        var project = await client.FindProjectByCodeAsync(code);
        return project == null ? null : ToAccounting(project);
    }

    public async Task<AccountingProject?> CreateAsync(AccountingProject project)
    {
        try
        {
            return ToAccounting(await client.CreateProjectAsync(new PowerOfficeProject
            {
                Code = project.Code,
                Name = project.Name,
                StartDate = project.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            }));
        }
        catch (PowerOfficeApiException ex) when (IsCodeInUse(ex))
        {
            return null;
        }
    }

    // v2 answers a taken code with 400 "The value \"EV-1\" is in use."
    private static bool IsCodeInUse(PowerOfficeApiException ex) =>
        ex.StatusCode == HttpStatusCode.BadRequest
        && ex.Message.Contains("is in use", StringComparison.OrdinalIgnoreCase);

    private static AccountingProject ToAccounting(PowerOfficeProject project) =>
        new(project.Code ?? throw new InvoicingException("PowerOffice returned a project without a code."),
            project.Name ?? "");
}
