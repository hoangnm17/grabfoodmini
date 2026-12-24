using GrabFood.Contracts;
using UserService.Domain;

namespace UserService.Application;

public record UpdateProfile(string? FullName, string? Address, string? Avatar);

public class ProfileUseCases(IProfileRepository profiles, IEventWriter events) : IEventHandler
{
    public async Task Handle(EventEnvelope e, CancellationToken ct)
    {
        if (e.EventType != "IdentityRegistered")
            throw new InvalidDataException("Unsupported User event");
        var data = e.Read<IdentityRegistered>();
        if (await profiles.Find(data.IdentityId, ct) == null)
            profiles.Add(new() { UserId = data.IdentityId, FullName = data.DisplayName });
        events.Add(
            EventEnvelope.Create(
                "UserProfileCreated",
                "user-service",
                data.IdentityId,
                new UserProfileCreated(data.IdentityId),
                e,
                false
            )
        );
    }

    public Task<UserProfile?> Get(string id, CancellationToken ct) => profiles.Find(id, ct);

    public async Task<UserProfile?> Update(string id, UpdateProfile data, CancellationToken ct)
    {
        var profile = await profiles.Find(id, ct);
        profile?.Update(
            data.FullName ?? profile.FullName,
            data.Address ?? profile.Address,
            data.Avatar ?? profile.Avatar
        );
        return profile;
    }
}
