using Backend.CoreApi;
using Backend.Groups;

namespace Backend.Reports;

/// <summary>A row of the membership report: a person and the groups they belong to.</summary>
/// <param name="Name">The person's display name from the Core API, "?" when it doesn't know the person.</param>
/// <param name="Groups">Group names, each followed by the membership's title in parentheses when it has one.</param>
public sealed record MembershipReportRow(Guid PersonUid, string Name, IReadOnlyList<string> Groups)
{
    public int GroupCount => Groups.Count;
}

/// <summary>Builds the report's rows.</summary>
public static class MembershipReportRows
{
    public const string UnknownName = "?";

    /// <summary>
    /// One row per person with a membership, by name (case-insensitive, by code point; equal names in membership
    /// order). A person's groups are in membership order (creation), each label once. Memberships whose group isn't
    /// among <paramref name="groups"/> are left out.
    /// </summary>
    public static IReadOnlyList<MembershipReportRow> Build(
        IEnumerable<MembershipView> memberships, IEnumerable<GroupView> groups, IEnumerable<PersonSummary> persons)
    {
        var groupNames = groups.ToDictionary(g => g.Id, g => g.Name);
        var names = new Dictionary<Guid, string>();
        foreach (var person in persons)
            names.TryAdd(person.Uid, person.DisplayName);

        // Insertion order: persons in the order of their first membership
        var groupsByPerson = new Dictionary<Guid, List<string>>();
        foreach (var membership in memberships.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id))
        {
            if (!groupNames.TryGetValue(membership.GroupId, out var groupName))
                continue;
            var label = string.IsNullOrWhiteSpace(membership.Title) ? groupName : $"{groupName} ({membership.Title})";
            if (!groupsByPerson.TryGetValue(membership.PersonUid, out var labels))
                groupsByPerson[membership.PersonUid] = labels = [];
            if (!labels.Contains(label))
                labels.Add(label);
        }

        return
        [
            .. groupsByPerson
                .Select(p => new MembershipReportRow(p.Key, names.GetValueOrDefault(p.Key, UnknownName), p.Value))
                // OrderBy is stable, so equal names keep membership order
                .OrderBy(r => r.Name.ToLowerInvariant(), StringComparer.Ordinal),
        ];
    }
}
