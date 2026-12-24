using UserService.Domain;

namespace UserService.Application;

public interface IProfileRepository
{
    Task<UserProfile?> Find(string identityId, CancellationToken ct);
    void Add(UserProfile profile);
}
