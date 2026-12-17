namespace GrabFood.Contracts;

// Transport-neutral application ports. No EF Core, ASP.NET Core or RabbitMQ dependency.
public interface IEventHandler
{
    Task Handle(EventEnvelope e, CancellationToken ct);
}

public interface IEventWriter
{
    void Add(EventEnvelope e);
}

public interface ILocalTransaction
{
    Task Execute(string key, Func<CancellationToken, Task> action, CancellationToken ct);
}
