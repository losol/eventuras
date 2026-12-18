#nullable enable

using System;
using System.Globalization;
using System.Threading.Tasks;
using NodaTime;

namespace Eventuras.Services.Invoicing.Projects;

/// <summary>A project in an accounting system, by its code there.</summary>
public sealed record AccountingProject(string Code, string Name, LocalDate? StartDate = null);

/// <summary>Project lookup and creation in one accounting system, such as PowerOffice.</summary>
public interface IAccountingProjectStore
{
    /// <summary>The project with this code, or null if there is none.</summary>
    Task<AccountingProject?> FindAsync(string code);

    /// <summary>The created project, or null if another caller took the code first.</summary>
    Task<AccountingProject?> CreateAsync(AccountingProject project);
}

/// <param name="Created">False when the project was already there.</param>
public sealed record ProjectSyncResult(AccountingProject Project, bool Created);

/// <summary>Finds or creates the accounting project for an event.</summary>
public static class ProjectSynchronizer
{
    public const string DefaultCodePrefix = "EV-";
    public const int MaxNameLength = 100;

    /// <summary>Looks the code up first, so a project made by hand or by a parallel invoice is reused.</summary>
    public static async Task<ProjectSyncResult> EnsureAsync(IAccountingProjectStore store, AccountingProject wanted)
    {
        var existing = await store.FindAsync(wanted.Code);
        if (existing != null)
        {
            return new ProjectSyncResult(existing, false);
        }

        var created = await store.CreateAsync(wanted);
        return created == null ? new ProjectSyncResult(wanted, false) : new ProjectSyncResult(created, true);
    }

    /// <summary>Code <c>{prefix}{event id}</c>, named after the event title and start date.</summary>
    public static AccountingProject ForEvent(InvoiceEvent invoiceEvent, string? codePrefix)
    {
        var prefix = string.IsNullOrWhiteSpace(codePrefix) ? DefaultCodePrefix : codePrefix.Trim();
        var code = prefix + invoiceEvent.Id.ToString(CultureInfo.InvariantCulture);

        var date = invoiceEvent.DateStart?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var title = string.IsNullOrWhiteSpace(invoiceEvent.Title) ? code : invoiceEvent.Title.Trim();
        var room = MaxNameLength - (date == null ? 0 : date.Length + 1);
        if (title.Length > room)
        {
            title = title[..room].TrimEnd();
        }

        return new AccountingProject(code, date == null ? title : $"{title} {date}", invoiceEvent.DateStart);
    }
}
