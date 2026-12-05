using Marten;

namespace Backend.Groups;

/// <summary>A group in a <see cref="GroupTree.Subtree"/>, with the names of the groups from the subtree's root to it.</summary>
public sealed record SubtreeGroup(GroupView Group, IReadOnlyList<string> Path);

/// <summary>
/// A tenant's groups as a tree, built in memory from their <see cref="GroupView"/>s (a few hundred per tenant).
/// </summary>
public sealed class GroupTree
{
    private readonly Dictionary<Guid, GroupView> _byId;
    private readonly ILookup<Guid?, GroupView> _children;

    public GroupTree(IEnumerable<GroupView> groups)
    {
        Groups = [.. ChartOrder(groups)];
        _byId = Groups.ToDictionary(g => g.Id);
        // Lookups keep the source order, so children are in chart order
        _children = Groups.ToLookup(g => g.ParentId);
    }

    /// <summary>Every group, in <see cref="ChartOrder"/>.</summary>
    public IReadOnlyList<GroupView> Groups { get; }

    /// <summary>The tenant's groups.</summary>
    public static async Task<GroupTree> LoadAsync(IQuerySession session, long tenantId, CancellationToken ct) =>
        new(await session.Query<GroupView>().Where(g => g.TenantId == tenantId).ToListAsync(ct));

    /// <summary>
    /// By sort order (unset last, like Postgres), then creation. The chart sorts siblings by sort order with a stable
    /// sort, so this order breaks its ties; the Flask backend broke them by legacy ID, which creation follows.
    /// </summary>
    public static IEnumerable<GroupView> ChartOrder(IEnumerable<GroupView> groups) =>
        groups
            .OrderBy(g => g.SortOrder is null)
            .ThenBy(g => g.SortOrder)
            .ThenBy(g => g.CreatedAt)
            .ThenBy(g => g.Id);

    /// <summary>
    /// The group and its descendants, depth-first with siblings in chart order, each with its path from the group.
    /// Empty when the tree has no such group. A group is visited once, so a parent cycle can't loop.
    /// </summary>
    public IReadOnlyList<SubtreeGroup> Subtree(Guid rootId)
    {
        if (!_byId.TryGetValue(rootId, out var root))
            return [];

        var result = new List<SubtreeGroup>();
        var visited = new HashSet<Guid>();
        var pending = new Stack<SubtreeGroup>();
        pending.Push(new SubtreeGroup(root, [root.Name]));
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current.Group.Id))
                continue;
            result.Add(current);
            // Reversed, so the first child is popped first
            foreach (var child in _children[current.Group.Id].Reverse())
                pending.Push(new SubtreeGroup(child, [.. current.Path, child.Name]));
        }

        return result;
    }
}
