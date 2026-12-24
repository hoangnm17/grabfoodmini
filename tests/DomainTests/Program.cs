using System.Text;
using GrabFood.Contracts;
using GrabFood.Messaging;
using OrderService.Application;
using OrderService.Domain;
using PaymentService.Application;
using PaymentService.Domain;
using RestaurantService.Application.Reservations;
using RestaurantService.Domain.Entities;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);

if (args.FirstOrDefault() == "roundtrip")
{
    string? line;
    while ((line = Console.ReadLine()) != null)
    {
        var e = EventEnvelope.Parse(line);
        Console.WriteLine(e.Serialize());
        if (e.EventType == "IdentityRegistered")
            Console.WriteLine(
                EventEnvelope
                    .Create(
                        "UserProfileCreated",
                        "user-service",
                        e.AggregateId,
                        new UserProfileCreated(e.AggregateId),
                        e,
                        false
                    )
                    .Serialize()
            );
    }
    return;
}
var passed = 0;
void Check(bool condition, string description)
{
    if (!condition)
        throw new Exception(description);
    Console.WriteLine("PASS " + description);
    passed++;
}
var ct = CancellationToken.None;
var writer = new Events();
var repository = new Orders();
var create = new OrderUseCases(repository, writer);
var order = await create.Create(
    "identity-objectid",
    "key",
    new("1", [new("1", 2)], "DINE_IN", "ONLINE", "table-1"),
    ct
);
Check(
    order.Status == "PENDING" && writer.All.Single().EventType == "OrderCreated",
    "order remains pending until event results"
);
_ = EventEnvelope.Parse(writer.All.Single().Serialize());
Check(
    ReferenceEquals(
        order,
        await create.Create(
            "identity-objectid",
            "key",
            new("1", [new("1", 2)], "DINE_IN", "ONLINE", "table-1"),
            ct
        )
    ),
    "request business idempotency"
);
try
{
    await create.Create(
        "identity-objectid",
        "key",
        new("1", [new("1", 3)], "DINE_IN", "ONLINE", "table-1"),
        ct
    );
    throw new Exception("Expected conflict");
}
catch (InvalidOperationException)
{
    Check(true, "different request body conflicts");
}
EventEnvelope Paid(Order o) =>
    EventEnvelope.Create(
        "PaymentSucceeded",
        "payment-service",
        o.Id,
        new PaymentSucceeded(o.Id, "reservation:" + o.Id, new("20000", "VND"), "payment:" + o.Id)
    );
EventEnvelope Accepted(Order o) =>
    EventEnvelope.Create(
        "RestaurantOrderAccepted",
        "restaurant-service",
        o.Id,
        new RestaurantOrderAccepted(
            o.Id,
            "1",
            "reservation:" + o.Id,
            [new("1", "Pho", 2, new("10000", "VND"))],
            new("20000", "VND"),
            "ONLINE",
            DateTimeOffset.UtcNow.AddMinutes(4).ToString("O")
        )
    );
var handler = new OrderEvents(repository, writer, create);
await handler.Handle(Paid(order), ct);
Check(order.Status == "PENDING", "payment before restaurant snapshot is deferred");
await handler.Handle(Accepted(order), ct);
Check(
    order.Status == "CONFIRMED" && writer.All.Count(x => x.EventType == "OrderConfirmed") == 1,
    "out-of-order payment confirms after validated price"
);
var cancelled = await create.Create(
    "owner",
    "cancel",
    new("1", [new("1", 2)], "DINE_IN", "ONLINE", "table-1"),
    ct
);
await create.Cancel(cancelled.Id, "cancel", ct);
await handler.Handle(Paid(cancelled), ct);
await handler.Handle(Accepted(cancelled), ct);
Check(
    cancelled.Status == "CANCELLING",
    "late payment and acceptance never confirm cancelled intent"
);
await handler.Handle(
    EventEnvelope.Create(
        "ReservationReleased",
        "restaurant-service",
        cancelled.Id,
        new ReservationReleased(cancelled.Id)
    ),
    ct
);
Check(cancelled.Status == "CANCELLING", "cancellation requires payment obligation acknowledgement");
await handler.Handle(
    EventEnvelope.Create(
        "PaymentCompensated",
        "payment-service",
        cancelled.Id,
        new PaymentCompensated(cancelled.Id)
    ),
    ct
);
Check(cancelled.Status == "CANCELLED", "cancellation completes after both obligations");

var payments = new Payments();
var paymentEvents = new Events();
var paymentUc = new PaymentUseCases(payments, paymentEvents);
var tombstoneId = "cancel-before-accept";
await paymentUc.Handle(
    EventEnvelope.Create(
        "OrderCancellationRequested",
        "order-service",
        tombstoneId,
        new OrderCancellationRequested(tombstoneId, "cancel")
    ),
    ct
);
var tombstone = payments.All[tombstoneId];
var dummyOrder = new Order { Id = tombstoneId };
await paymentUc.Handle(Accepted(dummyOrder), ct);
Check(
    tombstone.State == "VOIDED" && await paymentUc.Claim(tombstoneId, ct) == null,
    "payment tombstone prevents late charge"
);
await paymentUc.Handle(Accepted(new Order { Id = "expired-intent" }), ct);
payments.All["expired-intent"].Deadline = DateTime.UtcNow.AddSeconds(-1);
Check(
    await paymentUc.Claim("expired-intent", ct) == null
        && payments.All["expired-intent"].State == "FAILED",
    "persisted payment deadline prevents starting an expired charge after restart"
);
var unknownOrder = new Order { Id = "unknown" };
await paymentUc.Handle(Accepted(unknownOrder), ct);
var job = (await paymentUc.Claim(unknownOrder.Id, ct))!;
Check(
    await paymentUc.Claim(unknownOrder.Id, ct) == null,
    "payment lease prevents simultaneous provider calls"
);
await paymentUc.Complete(job, new("UNKNOWN"), ct);
Check(
    payments.All[unknownOrder.Id].State == "UNKNOWN"
        && !paymentEvents.All.Any(x =>
            x.EventType == "PaymentFailed" && x.AggregateId == unknownOrder.Id
        ),
    "timeout is uncertain and never definitive failure"
);
await paymentUc.Handle(
    EventEnvelope.Create(
        "OrderCancellationRequested",
        "order-service",
        unknownOrder.Id,
        new OrderCancellationRequested(unknownOrder.Id, "cancel")
    ),
    ct
);
payments.All[unknownOrder.Id].NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
job = (await paymentUc.Claim(unknownOrder.Id, ct))!;
await paymentUc.Complete(job, new("UNKNOWN"), ct);
Check(
    !payments.All[unknownOrder.Id].CompensationReported
        && payments.All[unknownOrder.Id].State == "UNKNOWN",
    "unknown charge blocks cancellation acknowledgement"
);
for (var i = 0; i < 4; i++)
{
    payments.All[unknownOrder.Id].NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
    job = (await paymentUc.Claim(unknownOrder.Id, ct))!;
    await paymentUc.Complete(job, new("REFUND_FAILED"), ct);
}
Check(
    payments.All[unknownOrder.Id].State == "COMPENSATION_PENDING"
        && !payments.All[unknownOrder.Id].CompensationReported,
    "refund retries bounded without false completion"
);
await paymentUc.RetryCompensation(unknownOrder.Id, ct);
job = (await paymentUc.Claim(unknownOrder.Id, ct))!;
await paymentUc.Complete(job, new("REFUNDED"), ct);
Check(
    payments.All[unknownOrder.Id].CompensationReported
        && paymentEvents.All.Any(x =>
            x.EventType == "PaymentCompensated" && x.AggregateId == unknownOrder.Id
        ),
    "confirmed refund closes obligation"
);

var reservations = new Reservations();
var reservationEvents = new Events();
var restaurantUc = new ReservationUseCases(reservations, reservationEvents);
EventEnvelope Created(string id) =>
    EventEnvelope.Create(
        "OrderCreated",
        "order-service",
        id,
        new OrderCreated(
            id,
            "1",
            [new("1", 2)],
            "DINE_IN",
            "CASH",
            DateTimeOffset.UtcNow.AddMinutes(5).ToString("O")
        )
    );
await restaurantUc.Handle(
    EventEnvelope.Create(
        "OrderCancellationRequested",
        "order-service",
        "r-cancel",
        new OrderCancellationRequested("r-cancel", "cancel")
    ),
    ct
);
await restaurantUc.Handle(Created("r-cancel"), ct);
Check(reservations.Reserved == 0, "restaurant cancel before create preserves stock");
await restaurantUc.Handle(Created("r-one"), ct);
await restaurantUc.Handle(Created("r-one"), ct);
Check(reservations.Reserved == 1, "business reservation key handles distinct duplicate event IDs");
for (var i = 0; i < 2; i++)
    await restaurantUc.Handle(
        EventEnvelope.Create(
            "OrderCancellationRequested",
            "order-service",
            "r-one",
            new OrderCancellationRequested("r-one", "cancel")
        ),
        ct
    );
Check(reservations.Released == 1, "stock released once");
foreach (var e in writer.All.Concat(paymentEvents.All).Concat(reservationEvents.All))
    _ = EventEnvelope.Parse(e.Serialize());
Check(true, "all application-produced events satisfy checked-in JSON Schema");
foreach (
    var assembly in new[]
    {
        typeof(Order).Assembly,
        typeof(Payment).Assembly,
        typeof(OrderReservation).Assembly,
        typeof(UserService.Domain.UserProfile).Assembly,
        typeof(OrderUseCases).Assembly,
        typeof(PaymentUseCases).Assembly,
        typeof(ReservationUseCases).Assembly,
        typeof(UserService.Application.ProfileUseCases).Assembly,
    }
)
    Check(
        !assembly
            .GetReferencedAssemblies()
            .Any(a =>
                a.Name!.StartsWith("Microsoft.EntityFrameworkCore")
                || a.Name.StartsWith("Microsoft.AspNetCore")
                || a.Name.StartsWith("RabbitMQ")
                || a.Name == "GrabFood.Messaging"
            ),
        assembly.GetName().Name + " has no infrastructure dependency"
    );
Console.WriteLine($"{passed} domain and contract checks passed");

class Events : IEventWriter
{
    public List<EventEnvelope> All = [];

    public void Add(EventEnvelope e) => All.Add(e);
}

class Orders : IOrderRepository
{
    public Dictionary<string, Order> All = [];

    public void Add(Order order) => All.Add(order.Id, order);

    public Task<Order?> Find(string id, CancellationToken ct) =>
        Task.FromResult(All.GetValueOrDefault(id));

    public Task<Order?> FindRequest(string key, CancellationToken ct) =>
        Task.FromResult(All.Values.SingleOrDefault(x => x.RequestKey == key));

    public Task<Order[]> History(string owner, CancellationToken ct) =>
        Task.FromResult(All.Values.Where(x => x.OwnerId == owner).ToArray());

    public Task<string[]> Expired(DateTime now, CancellationToken ct) =>
        Task.FromResult(All.Values.Where(x => x.Deadline < now).Select(x => x.Id).ToArray());
}

class Payments : IPaymentRepository
{
    public Dictionary<string, Payment> All = [];

    public void Add(Payment p) => All.Add(p.OrderId, p);

    public Task<Payment?> Find(string id, CancellationToken ct) =>
        Task.FromResult(All.GetValueOrDefault(id));

    public Task<string[]> Due(CancellationToken ct) => Task.FromResult(All.Keys.ToArray());
}

class Reservations : IReservationRepository
{
    public Dictionary<string, OrderReservation> All = [];
    public int Reserved;
    public int Released;

    public Task<OrderReservation?> Find(string id, CancellationToken ct) =>
        Task.FromResult(All.GetValueOrDefault(id));

    public void Add(OrderReservation r) => All.Add(r.OrderId, r);

    public Task<ReservationQuote> Reserve(string id, RequestedItem[] items, CancellationToken ct)
    {
        Reserved++;
        return Task.FromResult(
            new ReservationQuote([new("1", "Pho", 2, new("10000", "VND"))], "20000", null)
        );
    }

    public Task Release(PricedItem[] items, CancellationToken ct)
    {
        Released++;
        return Task.CompletedTask;
    }
}
