using System.Security.Claims;
using Backend.Auth;
using Backend.Groups;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace Backend.Features.MembershipTree;

/// <summary>A group in the org chart; the client builds the tree from <see cref="ParentGroupId"/>.</summary>
/// <param name="Label">The group's name.</param>
public record GroupNode(Guid GroupId, string Label, Guid? ParentGroupId, int MemberCount, int? SortOrder);

public static class Endpoints
{
    public static Task<ProblemDetails> Before(ClaimsPrincipal user, IAuthorizationService authorization) =>
        authorization.AuthorizeTenantAsync(user, user.GetChurchId()!.Value, AuthPolicies.TenantReader);

    [WolverineGet("/tree", OperationId = "ListGroups")]
    public static async Task<IReadOnlyList<GroupNode>> Get(
        ClaimsPrincipal user, IQuerySession session, CancellationToken ct)
    {
        var tree = await GroupTree.LoadAsync(session, user.GetChurchId()!.Value, ct);
        return ToNodes(tree.Groups);
    }

    /// <summary>In <see cref="GroupTree.ChartOrder"/>.</summary>
    public static IReadOnlyList<GroupNode> ToNodes(IEnumerable<GroupView> groups) =>
    [
        .. GroupTree.ChartOrder(groups)
            .Select(g => new GroupNode(g.Id, g.Name, g.ParentId, g.MemberCount, g.SortOrder)),
    ];
}
