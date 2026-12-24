using System.Security.Claims;
using GrabFood.Contracts;
using GrabFood.Messaging;
using UserService.Application;

namespace UserService.Api;

public static class ProfileEndpoints
{
    static object View(UserService.Domain.UserProfile p) =>
        new
        {
            _id = p.LegacyId ?? p.UserId,
            id = p.LegacyId ?? p.UserId,
            p.UserId,
            p.FullName,
            p.Address,
            p.Avatar,
            createdAt = DateTime.SpecifyKind(p.CreatedAt, DateTimeKind.Utc),
            updatedAt = DateTime.SpecifyKind(p.UpdatedAt, DateTimeKind.Utc),
        };

    public static void MapProfiles(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/users").RequireAuthorization("customer");
        group.MapGet(
            "/me",
            async (
                ClaimsPrincipal user,
                ProfileUseCases uc,
                HttpContext http,
                CancellationToken ct
            ) =>
            {
                var profile = await uc.Get(user.FindFirstValue("sub")!, ct);
                if (profile == null)
                {
                    http.Response.Headers.RetryAfter = "2";
                    return Results.Json(
                        new { status = "pending", code = "PROFILE_PENDING" },
                        statusCode: 202
                    );
                }
                return Results.Ok(
                    new { status = "success", data = new { profile = View(profile) } }
                );
            }
        );
        group.MapPut(
            "/me",
            async (
                ClaimsPrincipal user,
                UpdateProfile data,
                ProfileUseCases uc,
                ILocalTransaction tx,
                HttpContext http,
                CancellationToken ct
            ) =>
            {
                var id = user.FindFirstValue("sub")!;
                UserService.Domain.UserProfile? profile = null;
                await tx.Execute(id, async token => profile = await uc.Update(id, data, token), ct);
                if (profile == null)
                {
                    http.Response.Headers.RetryAfter = "2";
                    return Results.Json(
                        new { status = "pending", code = "PROFILE_PENDING" },
                        statusCode: 202
                    );
                }
                return Results.Ok(
                    new { status = "success", data = new { profile = View(profile) } }
                );
            }
        );
    }
}
