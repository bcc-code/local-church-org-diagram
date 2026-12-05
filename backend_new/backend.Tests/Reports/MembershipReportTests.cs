using Backend.CoreApi;
using Backend.Groups;
using Backend.Reports;
using Backend.Tests.CoreApi;
using Backend.Tests.Database;
using Backend.Tests.Features;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Backend.Tests.Reports;

public class MembershipReportTests
{
    private static readonly DateTimeOffset Day1 = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static GroupView Group(string name) => new(Guid.NewGuid(), name, null, 7, null, Day1);

    private static MembershipView Membership(GroupView group, Guid personUid, string? title = null, int day = 0) =>
        new(GroupIds.Membership(group.Id, personUid), group.Id, personUid, title, null, 7, Day1.AddDays(day));

    private static PersonSummary Person(Guid uid, string name) => new(uid, name, null);

    [Fact]
    public void Build_OneRowPerPersonWithGroupsInMembershipOrderAndTitlesInParentheses()
    {
        var (styre, ungdom) = (Group("Styre"), Group("Ungdom"));
        var kari = Guid.NewGuid();

        var rows = MembershipReportRows.Build(
            [Membership(ungdom, kari, "Leder", day: 2), Membership(styre, kari, day: 1)], [styre, ungdom],
            [Person(kari, "Kari")]);

        var row = rows.ShouldHaveSingleItem();
        row.ShouldBe(new MembershipReportRow(kari, "Kari", row.Groups));
        row.Groups.ShouldBe(["Styre", "Ungdom (Leder)"]);
        row.GroupCount.ShouldBe(2);
    }

    [Fact]
    public void Build_SortsByNameCaseInsensitivelyByCodePoint_EqualNamesInMembershipOrder()
    {
        var group = Group("Styre");
        var (zed, aase, ola, ola2, kari) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var rows = MembershipReportRows.Build(
            [
                Membership(group, zed, day: 0), Membership(group, aase, day: 1), Membership(group, ola2, day: 2),
                Membership(group, ola, day: 3), Membership(group, kari, day: 4),
            ],
            [group],
            [Person(zed, "zed"), Person(aase, "Åse"), Person(ola, "Ola"), Person(ola2, "ola"), Person(kari, "Kari")]);

        // Å sorts after z by code point
        rows.Select(r => r.PersonUid).ShouldBe([kari, ola2, ola, zed, aase]);
    }

    [Fact]
    public void Build_UnknownPersonsAreQuestionMark()
    {
        var group = Group("Styre");
        var unknown = Guid.NewGuid();

        MembershipReportRows.Build([Membership(group, unknown)], [group], [])
            .ShouldHaveSingleItem().Name.ShouldBe(MembershipReportRows.UnknownName);
    }

    [Fact]
    public void Build_ListsEqualGroupLabelsOnce()
    {
        // Two groups with the same name: the label is listed and counted once
        var (first, second, third) = (Group("Team"), Group("Team"), Group("Team"));
        var kari = Guid.NewGuid();

        var row = MembershipReportRows.Build(
                [Membership(first, kari, day: 0), Membership(second, kari, day: 1), Membership(third, kari, "Leder", day: 2)],
                [first, second, third], [Person(kari, "Kari")])
            .ShouldHaveSingleItem();

        row.Groups.ShouldBe(["Team", "Team (Leder)"]);
        row.GroupCount.ShouldBe(2);
    }

    [Fact]
    public void Build_LeavesOutMembershipsOfUnknownGroups()
    {
        var (group, gone) = (Group("Styre"), Group("Gone"));
        var (kari, ola) = (Guid.NewGuid(), Guid.NewGuid());

        var rows = MembershipReportRows.Build(
            [Membership(group, kari), Membership(gone, kari), Membership(gone, ola)], [group],
            [Person(kari, "Kari"), Person(ola, "Ola")]);

        rows.ShouldHaveSingleItem().Groups.ShouldBe(["Styre"]);
    }

    [Fact]
    public void Build_BlankTitleAddsNothing()
    {
        var group = Group("Styre");
        var kari = Guid.NewGuid();

        MembershipReportRows.Build([Membership(group, kari, " ")], [group], [Person(kari, "Kari")])
            .ShouldHaveSingleItem().Groups.ShouldBe(["Styre"]);
    }

    [Fact]
    public async Task Workbook_HasAHeaderAndARowPerPerson()
    {
        var (kari, unknown) = (Guid.NewGuid(), Guid.NewGuid());
        using var stream = new MemoryStream();

        await MembershipReportWorkbook.WriteAsync(stream,
            [
                new MembershipReportRow(kari, "Kari", ["Styre", "Ungdom (Leder)"]),
                new MembershipReportRow(unknown, "?", ["Styre"]),
            ],
            CancellationToken.None);

        var (name, rows) = Xlsx.ReadFirstSheet(stream.ToArray());
        name.ShouldBe(MembershipReportWorkbook.SheetName);
        rows.ShouldBe([
            ["Person UID", "Name", "Groups", "Group count"],
            [kari.ToString(), "Kari", "Styre; Ungdom (Leder)", "2"],
            [unknown.ToString(), "?", "Styre", "1"],
        ]);
    }
}

[Trait("Category", "Database")]
[Collection(DatabaseCollection.Name)]
public class MembershipReportDatabaseTests(DatabaseBackendFactory factory)
{
    private async Task<MembershipReport> LoadAsync(long? tenant)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await MembershipReport.LoadAsync(
            scope.ServiceProvider.GetRequiredService<IQuerySession>(),
            scope.ServiceProvider.GetRequiredService<IPersonDirectory>(),
            tenant, CancellationToken.None);
    }

    [DatabaseFact]
    public async Task ReportsTheTenantsMembershipsWithNamesFromTheCoreApi()
    {
        var tenant = Seed.NewTenant();
        var top = Seed.Group(tenant, "Top");
        var styre = Seed.Group(tenant, "Styre", top);
        var ungdom = Seed.Group(tenant, "Ungdom", top);
        var other = Seed.Group(Seed.NewTenant(), "Other tenant");
        var (kari, ola, unknown) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await factory.StoreAsync(top, styre, ungdom, other,
            Seed.Member(ungdom, kari, "Leder", createdAfter: 2), Seed.Member(styre, kari, createdAfter: 1),
            Seed.Member(styre, ola), Seed.Member(ungdom, unknown, "Kasserer"), Seed.Member(other, Guid.NewGuid()));
        factory.CoreApi.Persons = _ => [CoreApiStub.Person(kari, "Kari"), CoreApiStub.Person(ola, "ola")];

        var report = await LoadAsync(tenant);

        report.Memberships.ShouldBe(4);
        factory.CoreApi.PersonQueries.Last().FilteredUids().ShouldBe([kari, ola, unknown], ignoreOrder: true);
        report.Rows.Select(r => (r.PersonUid, r.Name, string.Join("|", r.Groups), r.GroupCount)).ShouldBe([
            (unknown, "?", "Ungdom (Kasserer)", 1),
            (kari, "Kari", "Styre|Ungdom (Leder)", 2),
            (ola, "ola", "Styre", 1),
        ]);
    }

    [DatabaseFact]
    public async Task WithoutATenant_ReportsEveryTenant()
    {
        var (first, second) = (Seed.Group(Seed.NewTenant(), "First"), Seed.Group(Seed.NewTenant(), "Second"));
        var (kari, ola) = (Guid.NewGuid(), Guid.NewGuid());
        await factory.StoreAsync(first, second, Seed.Member(first, kari), Seed.Member(second, ola));
        factory.CoreApi.Persons = _ => [];

        var report = await LoadAsync(tenant: null);

        // The database is shared with other tests, so only this test's persons are checked
        report.Rows.Where(r => r.PersonUid == kari || r.PersonUid == ola)
            .Select(r => (r.PersonUid, string.Join("|", r.Groups)))
            .ShouldBe([(kari, "First"), (ola, "Second")], ignoreOrder: true);
    }
}
