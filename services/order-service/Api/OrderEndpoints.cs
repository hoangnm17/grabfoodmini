using System.Security.Claims;
using GrabFood.Contracts;
using GrabFood.Messaging;
using OrderService.Application;
using OrderService.Domain;

namespace OrderService.Api;

public static class OrderEndpoints
{
    static bool Own(ClaimsPrincipal user, Order order) =>
        user.FindFirstValue("sub") == order.OwnerId || user.IsInRole("admin");

    static object View(Order order) =>
        new
        {
            orderId = order.Id,
            order.Status,
            order.Reason,
            order.RestaurantId,
            deadline = DateTime.SpecifyKind(order.Deadline, DateTimeKind.Utc),
            order.AmountMinor,
            currency = "VND",
            items = order.SnapshotJson == null
                ? null
                : System.Text.Json.JsonSerializer.Deserialize<object>(order.SnapshotJson),
        };

    public static void MapOrders(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/orders").RequireAuthorization();
        group.MapPost(
            "",
            async (
                CreateOrder input,
                ClaimsPrincipal user,
                HttpContext http,
                OrderUseCases uc,
                ILocalTransaction tx,
                CancellationToken ct
            ) =>
            {
                var role = user.FindFirstValue("role");
                if (role is not ("guest" or "customer" or "admin"))
                    return Results.Forbid();
                if (
                    role == "guest"
                    && (
                        input.Fulfillment != "DINE_IN"
                        || input.PaymentMethod != "CASH"
                        || input.RestaurantId != user.FindFirstValue("restaurantId")
                        || input.TableId != user.FindFirstValue("tableId")
                    )
                )
                    return Results.Forbid();
                if (input.Fulfillment == "DINE_IN" && string.IsNullOrWhiteSpace(input.TableId))
                    return Results.BadRequest(new { message = "tableId required for dine-in" });
                var owner = user.FindFirstValue("sub")!;
                var key = OrderUseCases.RequestKey(
                    owner,
                    http.Request.Headers["Idempotency-Key"].ToString()
                );
                Order? order = null;
                await tx.Execute(
                    "request:" + key,
                    async token => order = await uc.Create(owner, key, input, token),
                    ct
                );
                return Results.Accepted("/api/v1/orders/" + order!.Id, View(order));
            }
        );
        group
            .MapGet(
                "",
                async (ClaimsPrincipal user, OrderUseCases uc, CancellationToken ct) =>
                    Results.Ok((await uc.History(user.FindFirstValue("sub")!, ct)).Select(View))
            )
            .RequireAuthorization("customer");
        group.MapGet(
            "/{id}",
            async (string id, ClaimsPrincipal user, OrderUseCases uc, CancellationToken ct) =>
            {
                var o = await uc.Get(id, ct);
                return o == null ? Results.NotFound()
                    : !Own(user, o) ? Results.Forbid()
                    : Results.Ok(View(o));
            }
        );
        group.MapPost(
            "/{id}/cancel",
            async (
                string id,
                ClaimsPrincipal user,
                OrderUseCases uc,
                ILocalTransaction tx,
                CancellationToken ct
            ) =>
            {
                Order? order = null;
                await tx.Execute(
                    id,
                    async token =>
                    {
                        order = await uc.Get(id, token);
                        if (order != null)
                        {
                            if (!Own(user, order))
                                throw new UnauthorizedAccessException();
                            await uc.Cancel(id, "user cancelled", token);
                        }
                    },
                    ct
                );
                return order == null
                    ? Results.NotFound()
                    : Results.Accepted("/api/v1/orders/" + id, View(order));
            }
        );
    }
}
