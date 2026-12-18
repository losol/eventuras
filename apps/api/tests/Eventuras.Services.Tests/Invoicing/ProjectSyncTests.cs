#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Projects;
using NodaTime;
using Xunit;

namespace Eventuras.Services.Tests.Invoicing;

public class ProjectSyncTests
{
    private sealed class FakeStore(params AccountingProject[] existing) : IAccountingProjectStore
    {
        public List<string> Lookups { get; } = [];
        public List<AccountingProject> Created { get; } = [];
        public bool CodeTaken { get; init; }

        public Task<AccountingProject?> FindAsync(string code)
        {
            Lookups.Add(code);
            return Task.FromResult<AccountingProject?>(
                System.Array.Find(existing, p => p.Code == code));
        }

        public Task<AccountingProject?> CreateAsync(AccountingProject project)
        {
            if (CodeTaken)
            {
                return Task.FromResult<AccountingProject?>(null);
            }

            Created.Add(project);
            return Task.FromResult<AccountingProject?>(project);
        }
    }

    private static readonly AccountingProject Wanted = new("EV-42", "Kurs 2027-02-03");

    [Fact]
    public async Task Should_Create_The_Project_When_The_Lookup_Finds_None()
    {
        var store = new FakeStore();

        var result = await ProjectSynchronizer.EnsureAsync(store, Wanted);

        Assert.Equal(["EV-42"], store.Lookups);
        Assert.Equal([Wanted], store.Created);
        Assert.True(result.Created);
    }

    [Fact]
    public async Task Should_Reuse_A_Project_Found_By_Code()
    {
        var existing = new AccountingProject("EV-42", "Laget for hånd");
        var store = new FakeStore(existing);

        var result = await ProjectSynchronizer.EnsureAsync(store, Wanted);

        Assert.Empty(store.Created);
        Assert.Equal(new ProjectSyncResult(existing, false), result);
    }

    [Fact]
    public async Task Should_Reuse_The_Code_When_It_Was_Taken_During_Creation()
    {
        var result = await ProjectSynchronizer.EnsureAsync(new FakeStore { CodeTaken = true }, Wanted);

        Assert.Equal(new ProjectSyncResult(Wanted, false), result);
    }

    [Theory]
    [InlineData(null, "EV-42")]
    [InlineData(" ", "EV-42")]
    [InlineData(" KURS-", "KURS-42")]
    public void Should_Code_The_Project_By_Event_Id_With_The_Prefix(string? prefix, string code)
    {
        var project = ProjectSynchronizer.ForEvent(new InvoiceEvent(42, "Kurs", null), prefix);

        Assert.Equal(code, project.Code);
        Assert.Equal("Kurs", project.Name);
        Assert.Null(project.StartDate);
    }

    [Fact]
    public void Should_Name_The_Project_By_Title_And_Start_Date()
    {
        var project = ProjectSynchronizer.ForEvent(
            new InvoiceEvent(42, " Kurs i førstehjelp ", new LocalDate(2027, 2, 3)), null);

        Assert.Equal("Kurs i førstehjelp 2027-02-03", project.Name);
        Assert.Equal(new LocalDate(2027, 2, 3), project.StartDate);
    }

    [Fact]
    public void Should_Shorten_A_Long_Title_And_Keep_The_Date()
    {
        var project = ProjectSynchronizer.ForEvent(
            new InvoiceEvent(42, new string('x', 150), new LocalDate(2027, 2, 3)), null);

        Assert.Equal(ProjectSynchronizer.MaxNameLength, project.Name.Length);
        Assert.EndsWith(" 2027-02-03", project.Name);
    }
}
