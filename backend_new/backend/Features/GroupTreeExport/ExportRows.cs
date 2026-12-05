using Backend.CoreApi;
using Backend.Features.GroupMembershipListing;
using MemberListing = Backend.Features.GroupMembershipListing.Endpoints;
using Backend.Groups;

namespace Backend.Features.GroupTreeExport;

/// <summary>A row of the export: one per membership, or one with a blank member for a group without members.</summary>
/// <param name="Path">The group names from the exported group to this one, joined by <see cref="ExportRows.PathSeparator"/>.</param>
public sealed record ExportRow(string Path, string GroupName, string? MemberName, string? Title);

public static class ExportRows
{
    public const string PathSeparator = " / ";

    /// <summary>
    /// The subtree's rows, by path (name by name, case-insensitive by code point, as <see cref="MemberOrdering"/>), equal
    /// paths in tree order, and each group's members in <see cref="MemberOrdering"/>. Persons the Core API doesn't know
    /// are "?", as in the group's member list.
    /// </summary>
    public static IReadOnlyList<ExportRow> Build(
        IReadOnlyList<SubtreeGroup> subtree, IEnumerable<MembershipView> memberships, IEnumerable<PersonSummary> persons)
    {
        var personList = persons.ToList();
        var membershipsByGroup = memberships.ToLookup(m => m.GroupId);

        return
        [
            .. subtree
                .OrderBy(g => g.Path, PathComparer.Instance)
                .SelectMany(g =>
                {
                    var path = string.Join(PathSeparator, g.Path);
                    var members = MemberListing.ToMembers(membershipsByGroup[g.Group.Id], personList);
                    return members.Count == 0
                        ? [new ExportRow(path, g.Group.Name, null, null)]
                        : members.Select(m => new ExportRow(path, g.Group.Name, m.Name, m.Title));
                }),
        ];
    }

    /// <summary>Compares paths name by name, so a group's descendants follow it before any sibling sorting after it.</summary>
    private sealed class PathComparer : IComparer<IReadOnlyList<string>>
    {
        public static readonly PathComparer Instance = new();

        public int Compare(IReadOnlyList<string>? x, IReadOnlyList<string>? y)
        {
            for (var i = 0; i < Math.Min(x!.Count, y!.Count); i++)
            {
                var result = string.CompareOrdinal(Key(x[i]), Key(y[i]));
                if (result != 0)
                    return result;
            }

            return x.Count.CompareTo(y.Count);
        }

        private static string Key(string name) => name.Trim().ToLowerInvariant();
    }
}
