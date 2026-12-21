using Microsoft.EntityFrameworkCore;
using UserService.Application;
using UserService.Domain;

namespace UserService.Infrastructure;

public class ProfileRepository(UserDb db) : IProfileRepository
{
    public Task<UserProfile?> Find(string identityId, CancellationToken ct) =>
        db.Profiles.SingleOrDefaultAsync(x => x.UserId == identityId, ct);

    public void Add(UserProfile profile) => db.Profiles.Add(profile);
}
