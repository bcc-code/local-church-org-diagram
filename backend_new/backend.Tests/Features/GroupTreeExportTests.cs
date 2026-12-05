using System.Net;
using Backend.CoreApi;
using Backend.Features.GroupTreeExport;
using Backend.Groups;
using Backend.Tests.Api;
using Backend.Tests.Auth;
using Backend.Tests.CoreApi;
using Backend.Tests.Database;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Shouldly;

namespace Backend.Tests.Features;

public class GroupTreeExportTests
{
    private static readonly DateTimeOffset Day1 = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static GroupView Group(string name, GroupView? parent = null, int? sortOrder = null) =>
        new(Guid.NewGuid(), name, parent?.Id, 7, sortOrder, Day1);

    private static MembershipView Membership(GroupView group, Guid personUid, string? title = null) =>
        new(GroupIds.Membership(group.Id, personUid), group.Id, personUid, title, null, 7, Day1);

    private static IReadOnlyList<ExportRow> Rows(
        GroupView root, IEnumerable<GroupView> groups, IEnumerable<MembershipView> memberships,
        params PersonSummary[] persons) =>
        ExportRows.Build(new GroupTree(groups).Subtree(root.Id), memberships, persons);

    [Fact]
    public void Build_SortsByPathNameByNameCaseInsensitively()
    {
        var root = Group("Root");
        // Chart order (sort order) differs from the export's (path)
        var b = Group("b", root, sortOrder: 0);
        var a = Group("A", root, sortOrder: 1);
        var aChild = Group("Z", a);
        // "A Z" sorts after "A / Z" name by name, though before it as a string
        var aSpace = Group("A Z", root, sortOrder: 2);

        Rows(root, [root, b, a, aChild, aSpace], []).Select(r => r.Path)
            .ShouldBe(["Root", "Root / A", "Root / A / Z", "Root / A Z", "Root / b"]);
    }

    [Fact]
    public void Build_EqualPaths_KeepTreeOrder()
    {
        var root = Group("Root");
        var first = Group("Team", root, sortOrder: 0);
        var second = Group("Team", root, sortOrder: 1);
        var person = Guid.NewGuid();

        Rows(root, [root, second, first], [Membership(second, person)], new PersonSummary(person, "Ola", null))
            .Select(r => r.MemberName).ShouldBe([null, null, "Ola"]);
    }

    [Fact]
    public void Build_GroupWithoutMembers_HasOneBlankRow()
    {
        var root = Group("Root");

        Rows(root, [root], []).ShouldBe([new ExportRow("Root", "Root", null, null)]);
    }

    [Fact]
    public void Build_MembersInMemberOrderingWithUnknownPersonsAsQuestionMark()
    {
        var root = Group("Root");
        var (kari, ola, unknown) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Rows(root, [root],
                [Membership(root, ola), Membership(root, kari, "Leder"), Membership(root, unknown, "Kasserer")],
                new PersonSummary(kari, "Kari", null), new PersonSummary(ola, "Ola", null))
            .ShouldBe([
                new ExportRow("Root", "Root", "Kari", "Leder"),
                new ExportRow("Root", "Root", "?", "Kasserer"),
                new ExportRow("Root", "Root", "Ola", null),
            ]);
    }

    [Fact]
    public void Build_APersonInSeveralGroups_HasARowForEach()
    {
        var root = Group("Root");
        var child = Group("Child", root);
        var person = Guid.NewGuid();

        Rows(root, [root, child], [Membership(root, person, "Leder"), Membership(child, person)],
                new PersonSummary(person, "Kari", null))
            .ShouldBe([
                new ExportRow("Root", "Root", "Kari", "Leder"),
                new ExportRow("Root / Child", "Child", "Kari", null),
            ]);
    }

    [Fact]
    public void Build_LeavesOutGroupsOutsideTheSubtree()
    {
        var root = Group("Root");
        var parent = Group("Parent");
        var middle = Group("Middle", parent);
        var sibling = Group("Sibling", parent);
        var leaf = Group("Leaf", middle);

        Rows(middle, [root, parent, middle, sibling, leaf], []).Select(r => r.Path)
            .ShouldBe(["Middle", "Middle / Leaf"]);
    }

    [Theory]
    [InlineData("Ungdom", "Ungdom.xlsx")]
    [InlineData("Styre/Råd: \"A\"?", "Styre_Råd_ _A__.xlsx")]
    [InlineData(" Ledere... ", "Ledere.xlsx")]
    [InlineData("...", "export.xlsx")]
    public void FileName_ReplacesInvalidCharacters(string groupName, string expected) =>
        ExportWorkbook.FileName(groupName).ShouldBe(expected);
}

[Trait("Category", "Database")]
[Collection(DatabaseCollection.Name)]
public class GroupTreeExportDatabaseTests(DatabaseBackendFactory factory)
{
    [DatabaseFact]
    public async Task ExportsTheGroupAndItsDescendants()
    {
        var tenant = Seed.NewTenant();
        var top = Seed.Group(tenant, "Top");
        var root = Seed.Group(tenant, "Ungdom", top);
        var leaders = Seed.Group(tenant, "Ledere", root, sortOrder: 0);
        var empty = Seed.Group(tenant, "Arrangement", root, sortOrder: 1);
        var sibling = Seed.Group(tenant, "Sibling", top);
        var (kari, ola, unknown) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await factory.StoreAsync(top, root, leaders, empty, sibling,
            Seed.Member(root, kari, "Leder"), Seed.Member(leaders, ola), Seed.Member(leaders, unknown, "Kasserer"),
            Seed.Member(top, Guid.NewGuid()), Seed.Member(sibling, Guid.NewGuid()));
        factory.CoreApi.Persons = _ => [CoreApiStub.Person(kari, "Kari"), CoreApiStub.Person(ola, "Ola")];

        var response = await factory.CreateClient(TestUser.LocalAdmin(tenant))
            .GetAsync($"/api/groups/{root.GroupId}/export");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(ExportWorkbook.ContentType);
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileNameStar.ShouldBe("Ungdom.xlsx");
        factory.CoreApi.PersonQueries.Last().FilteredUids().ShouldBe([kari, ola, unknown], ignoreOrder: true);

        var (sheetName, rows) = ReadSheet(await response.Content.ReadAsByteArrayAsync());
        sheetName.ShouldBe(ExportWorkbook.SheetName);
        rows.ShouldBe([
            ["Path", "Group name", "Member name", "Title"],
            ["Ungdom", "Ungdom", "Kari", "Leder"],
            ["Ungdom / Arrangement", "Arrangement", "", ""],
            ["Ungdom / Ledere", "Ledere", "?", "Kasserer"],
            ["Ungdom / Ledere", "Ledere", "Ola", ""],
        ]);
    }

    [DatabaseFact]
    public async Task UnknownGroup_IsNotFound()
    {
        var response = await factory.CreateClient(TestUser.Global())
            .GetAsync($"/api/groups/{Guid.NewGuid()}/export");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadJsonAsync()).ShouldBeJson(new { error = Endpoints.GroupNotFound });
    }

    public static TheoryData<string, TestUser?, HttpStatusCode> Callers => AdminWrites.Callers(HttpStatusCode.OK);

    [DatabaseTheory]
    [MemberData(nameof(Callers))]
    public async Task OnlyTheGroupsAdminsMayExport(string _, TestUser? caller, HttpStatusCode expected)
    {
        var group = Seed.Group(AdminWrites.Tenant, "Styre");
        await factory.StoreAsync(group);

        var response = await AdminWrites.Client(factory, caller).GetAsync($"/api/groups/{group.GroupId}/export");

        response.StatusCode.ShouldBe(expected);
    }

    /// <summary>The first sheet's name and its rows as text, blank cells as "".</summary>
    private static (string Name, List<string[]> Rows) ReadSheet(byte[] xlsx)
    {
        using var document = SpreadsheetDocument.Open(new MemoryStream(xlsx), isEditable: false);
        var workbook = document.WorkbookPart!;
        var sheet = workbook.Workbook.Descendants<Sheet>().First();
        var part = (WorksheetPart)workbook.GetPartById(sheet.Id!);
        var shared = workbook.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>()
            .Select(s => s.InnerText).ToList();

        var rows = part.Worksheet.Descendants<Row>().Select(row =>
        {
            var cells = new string[4];
            Array.Fill(cells, "");
            foreach (var (cell, index) in row.Elements<Cell>().Select((c, i) => (c, i)))
            {
                // SpreadCheetah may leave out cell references
                var column = cell.CellReference?.Value is { } reference ? reference[0] - 'A' : index;
                cells[column] = cell.DataType?.Value == CellValues.SharedString
                    ? shared![int.Parse(cell.InnerText)]
                    : cell.InnerText;
            }

            return cells;
        }).ToList();
        return (sheet.Name!, rows);
    }
}
