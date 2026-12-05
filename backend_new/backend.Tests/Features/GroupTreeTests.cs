using Backend.Groups;
using Shouldly;

namespace Backend.Tests.Features;

public class GroupTreeTests
{
    private static readonly DateTimeOffset Day1 = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static GroupView Group(string name, GroupView? parent = null, int? sortOrder = null, int createdAfter = 0) =>
        new(Guid.NewGuid(), name, parent?.Id, 7, sortOrder, Day1.AddMinutes(createdAfter));

    [Fact]
    public void ChartOrder_BySortOrderUnsetLastThenCreation()
    {
        GroupTree.ChartOrder([
            Group("unset", sortOrder: null),
            Group("1 later", sortOrder: 1, createdAfter: 1),
            Group("1 earlier", sortOrder: 1),
            Group("0", sortOrder: 0, createdAfter: 2),
        ]).Select(g => g.Name).ShouldBe(["0", "1 earlier", "1 later", "unset"]);
    }

    [Fact]
    public void Subtree_IsTheGroupAndItsDescendantsDepthFirstInChartOrder()
    {
        var root = Group("Root");
        var b = Group("B", root, sortOrder: 1);
        var a = Group("A", root, sortOrder: 0);
        var a1 = Group("A1", a);
        var b1 = Group("B1", b);
        var outside = Group("Outside");
        var outsideChild = Group("Outside child", outside);
        var tree = new GroupTree([b1, outsideChild, b, a1, root, outside, a]);

        tree.Subtree(root.Id).Select(g => (g.Group.Name, string.Join("/", g.Path))).ShouldBe([
            ("Root", "Root"), ("A", "Root/A"), ("A1", "Root/A/A1"), ("B", "Root/B"), ("B1", "Root/B/B1"),
        ]);
    }

    [Fact]
    public void Subtree_OfALeaf_IsTheGroup()
    {
        var root = Group("Root");
        var leaf = Group("Leaf", root);

        new GroupTree([root, leaf]).Subtree(leaf.Id).ShouldHaveSingleItem().Group.ShouldBe(leaf);
    }

    [Fact]
    public void Subtree_PathStartsAtTheGivenGroup()
    {
        var root = Group("Root");
        var middle = Group("Middle", root);
        var leaf = Group("Leaf", middle);

        new GroupTree([root, middle, leaf]).Subtree(middle.Id).Select(g => g.Path)
            .ShouldBe([["Middle"], ["Middle", "Leaf"]]);
    }

    [Fact]
    public void Subtree_OfAnUnknownGroup_IsEmpty() =>
        new GroupTree([Group("Root")]).Subtree(Guid.NewGuid()).ShouldBeEmpty();

    [Fact]
    public void Subtree_WithAParentCycle_VisitsEachGroupOnce()
    {
        var aId = Guid.NewGuid();
        var bId = Guid.NewGuid();
        var a = new GroupView(aId, "A", bId, 7, null, Day1);
        var b = new GroupView(bId, "B", aId, 7, null, Day1);

        new GroupTree([a, b]).Subtree(aId).Select(g => g.Group.Name).ShouldBe(["A", "B"]);
    }
}
