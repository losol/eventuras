#nullable enable
using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.PowerOffice;

public partial class PowerOfficeClient
{
    /// <summary>The project with this code, archived or not, or null if there is none.</summary>
    public async Task<PowerOfficeProject?> FindProjectByCodeAsync(string code,
        CancellationToken cancellationToken = default)
    {
        var projects = await GetListAsync<PowerOfficeProject>(
            $"Projects?projectCodes={Uri.EscapeDataString(code)}", cancellationToken);
        return projects.FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Needs the Project_Full role on the client.</summary>
    public Task<PowerOfficeProject> CreateProjectAsync(PowerOfficeProject project,
        CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeProject>(HttpMethod.Post, "Projects", project, cancellationToken: cancellationToken);
}
