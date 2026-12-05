using Backend.CoreApi;
using Backend.Groups;
using JasperFx.CommandLine;
using Marten;

namespace Backend.Reports;

// The membership report (every person with a membership and their groups) as an Excel file, from the command line
// (JasperFx command, see RunJasperFxCommands in Program.cs). Read-only. The host is built but not started: no web
// server, no Wolverine.
//
//   dotnet run --project backend -- membership-report [--output <file.xlsx>] [--tenant <id>]

public class MembershipReportInput : NetCoreInput
{
    public const string DefaultOutput = "membership-report.xlsx";

    [Description($"The Excel file to write, replaced if it exists (default: {DefaultOutput} in the current directory)")]
    public string? OutputFlag { get; set; }

    [Description("Only this tenant's (BCC church ID) memberships (default: every tenant)")]
    public long? TenantFlag { get; set; }
}

[Description("Writes the membership report (every person with a membership and their groups) as an Excel file",
    Name = Name)]
public class MembershipReportCommand : JasperFxAsyncCommand<MembershipReportInput>
{
    public const string Name = "membership-report";

    public override async Task<bool> Execute(MembershipReportInput input)
    {
        var ct = CancellationToken.None;
        var path = Path.GetFullPath(input.OutputFlag ?? MembershipReportInput.DefaultOutput);
        try
        {
            using var host = input.BuildHost();
            await using var scope = host.Services.CreateAsyncScope();
            var report = await MembershipReport.LoadAsync(
                scope.ServiceProvider.GetRequiredService<IQuerySession>(),
                scope.ServiceProvider.GetRequiredService<IPersonDirectory>(),
                input.TenantFlag, ct);

            // Written only once everything is loaded, so a failure leaves no half-written file
            await using (var file = File.Create(path))
                await MembershipReportWorkbook.WriteAsync(file, report.Rows, ct);

            Console.WriteLine($"Wrote {path}");
            Console.WriteLine($"Persons:           {report.Rows.Count}");
            Console.WriteLine($"Memberships:       {report.Memberships}");
            Console.WriteLine($"Unknown persons:   {report.Rows.Count(r => r.Name == MembershipReportRows.UnknownName)}");
            return true;
        }
        catch (CoreApiNotConfiguredException e)
        {
            Console.Error.WriteLine($"Error: {e.Message}");
            return false;
        }
    }
}

/// <summary>The report's rows, and the memberships they were built from.</summary>
public sealed record MembershipReport(IReadOnlyList<MembershipReportRow> Rows, int Memberships)
{
    /// <summary>
    /// Every membership (or one tenant's) from the projections, with person names from the Core API, looked up per
    /// tenant (<see cref="IPersonDirectory.GetByUidsAsync(long, IEnumerable{Guid}, CancellationToken)"/>).
    /// </summary>
    public static async Task<MembershipReport> LoadAsync(
        IQuerySession session, IPersonDirectory persons, long? tenantId, CancellationToken ct)
    {
        IReadOnlyList<GroupView> groups = tenantId is { } groupTenant
            ? await session.Query<GroupView>().Where(g => g.TenantId == groupTenant).ToListAsync(ct)
            : await session.Query<GroupView>().ToListAsync(ct);
        IReadOnlyList<MembershipView> memberships = tenantId is { } membershipTenant
            ? await session.Query<MembershipView>().Where(m => m.TenantId == membershipTenant).ToListAsync(ct)
            : await session.Query<MembershipView>().ToListAsync(ct);

        var found = new List<PersonSummary>();
        foreach (var tenant in memberships.GroupBy(m => m.TenantId))
            found.AddRange(await persons.GetByUidsAsync(tenant.Key, tenant.Select(m => m.PersonUid), ct));

        return new MembershipReport(MembershipReportRows.Build(memberships, groups, found), memberships.Count);
    }
}
