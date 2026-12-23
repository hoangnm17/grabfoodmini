using GrabFood.Contracts;
using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using PaymentService.Application;
using PaymentService.Infrastructure;

namespace PaymentService.Api;

public static class PaymentEndpoints
{
    public static void MapPayments(this WebApplication app)
    {
        app.MapPost(
                "/api/v1/payments",
                () =>
                    Results.Conflict(
                        new
                        {
                            message = "Create an order; payment is driven by validated RestaurantOrderAccepted",
                        }
                    )
            )
            .RequireAuthorization("customer");
        app.MapGet(
                "/api/v1/payments/{orderId}",
                async (string orderId, IPaymentRepository repo, CancellationToken ct) =>
                {
                    var p = await repo.Find(orderId, ct);
                    return p == null
                        ? Results.NotFound()
                        : Results.Ok(
                            new
                            {
                                p.OrderId,
                                p.State,
                                p.CancelRequested,
                                p.RefundAttempts,
                                p.AmountMinor,
                                p.Currency,
                            }
                        );
                }
            )
            .RequireAuthorization("admin");
        app.MapPost(
                "/api/v1/payments/{orderId}/retry-compensation",
                async (
                    string orderId,
                    ILocalTransaction tx,
                    PaymentUseCases uc,
                    CancellationToken ct
                ) =>
                {
                    await tx.Execute(orderId, token => uc.RetryCompensation(orderId, token), ct);
                    return Results.Accepted();
                }
            )
            .RequireAuthorization("admin");
        if (app.Configuration["MOCK_CONTROL_ENABLED"] == "true")
            app.MapPut(
                    "/api/v1/payments/mock/scenarios/{orderId}",
                    async (
                        string orderId,
                        MockScenario input,
                        PaymentDb db,
                        ILocalTransaction tx,
                        CancellationToken ct
                    ) =>
                    {
                        if (
                            input.Mode
                            is not (
                                "success"
                                or "failure"
                                or "timeout"
                                or "late-success"
                                or "refund-failure"
                            )
                        )
                            return Results.BadRequest();
                        await tx.Execute(
                            "provider:" + orderId,
                            async token =>
                            {
                                var row = await db.MockScenarios.SingleOrDefaultAsync(
                                    x => x.OrderId == orderId,
                                    token
                                );
                                if (row == null)
                                    db.MockScenarios.Add(
                                        new() { OrderId = orderId, Mode = input.Mode }
                                    );
                                else
                                    row.Mode = input.Mode;
                            },
                            ct
                        );
                        return Results.Ok();
                    }
                )
                .RequireAuthorization("admin");
    }
}
