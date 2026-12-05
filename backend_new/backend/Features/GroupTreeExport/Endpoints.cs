using System.Security.Claims;
using Backend.Api;
using Backend.Auth;
using Backend.CoreApi;
using Backend.Groups;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace Backend.Features.GroupTreeExport;

/// <summary>
/// A group and all its descendants with their members as an Excel file (<see cref="ExportWorkbook"/>), for the group's
/// admins (<see cref="AuthPolicies.TenantAdmin"/> for the group's own tenant). For anyone else signed in the group is
/// unknown (404), as with the admin changes.
/// </summary>
public static class Endpoints
{
    public const string GroupNotFound = "Group not found";

    /// <summary>The group, or null when it's unknown or not the user's to administer.</summary>
    public static async Task<GroupView?> LoadAsync(
        Guid groupId, IQuerySession session, ClaimsPrincipal user, IAuthorizationService authorization,
        CancellationToken ct)
    {
        var group = await session.LoadAsync<GroupView>(groupId, ct);
        return group is not null && await authorization.IsAllowedAsync(user, group, AuthPolicies.TenantAdmin)
            ? group
            : null;
    }

    public static ProblemDetails Validate(GroupView? group) =>
        group is null
            ? new ProblemDetails { Status = StatusCodes.Status404NotFound, Detail = GroupNotFound }
            : WolverineContinue.NoProblems;

    [ApiNotFound]
    [ProducesResponseType(typeof(Stream), StatusCodes.Status200OK, ExportWorkbook.ContentType)]
    [WolverineGet("/groups/{groupId}/export", OperationId = "ExportGroupTree")]
    public static async Task<IResult> Get(
        GroupView group, IQuerySession session, IPersonDirectory persons, CancellationToken ct)
    {
        var tree = await GroupTree.LoadAsync(session, group.TenantId, ct);
        var subtree = tree.Subtree(group.Id);
        List<Guid> groupIds = [.. subtree.Select(g => g.Group.Id)];
        var memberships = await session.Query<MembershipView>()
            .Where(m => m.TenantId == group.TenantId && groupIds.Contains(m.GroupId))
            .ToListAsync(ct);
        // Before the response starts, so a Core API failure is an error response, not a broken file
        var found = await persons.GetByUidsAsync(group.TenantId, memberships.Select(m => m.PersonUid), ct);
        var rows = ExportRows.Build(subtree, memberships, found);

        return Results.Stream(
            body => ExportWorkbook.WriteToResponseAsync(body, rows, ct),
            ExportWorkbook.ContentType,
            ExportWorkbook.FileName(group.Name));
    }
}
