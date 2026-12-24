using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserService.Domain;
using UserService.Infrastructure;

if (args.Length < 1)
    throw new ArgumentException("JSONL path required, optional --verify for read-only check");
var verifyOnly = args.Contains("--verify");
var source = Path.GetFullPath(args[0]);
var rows = File.ReadLines(source)
    .Where(s => !string.IsNullOrWhiteSpace(s))
    .Select(s =>
        JsonSerializer.Deserialize<Row>(s, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new ArgumentException("Bad row")
    )
    .ToArray();
if (
    rows.Any(r =>
        string.IsNullOrWhiteSpace(r.UserId)
        || r.UserId.Length > 200
        || string.IsNullOrWhiteSpace(r.LegacyId)
        || r.LegacyId.Length > 200
    )
    || rows.Select(r => r.UserId).Distinct().Count() != rows.Length
    || rows.Select(r => r.LegacyId).Distinct().Count() != rows.Length
)
    throw new ArgumentException("Missing, duplicate or invalid ID mapping");
foreach (var row in rows)
    new UserProfile().Update(row.FullName, row.Address, row.Avatar); // validate all rows before writes
var connection =
    Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
    ?? throw new ArgumentException("DB_CONNECTION_STRING required");
await using var db = new UserDb(
    new DbContextOptionsBuilder<UserDb>().UseSqlServer(connection).Options
);
await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
var inserted = 0;
foreach (var row in rows)
{
    var profile = await db.Profiles.SingleOrDefaultAsync(x =>
        x.UserId == row.UserId || x.LegacyId == row.LegacyId
    );
    if (profile == null)
    {
        if (verifyOnly)
            throw new InvalidOperationException("Missing target mapping " + row.LegacyId);
        profile = new() { UserId = row.UserId, LegacyId = row.LegacyId };
        profile.Update(row.FullName, row.Address, row.Avatar);
        db.Profiles.Add(profile);
        inserted++;
    }
    else
    {
        if (
            profile.UserId != row.UserId
            || profile.LegacyId != row.LegacyId
            || profile.FullName != row.FullName
            || profile.Address != row.Address
            || profile.Avatar != row.Avatar
        )
            throw new InvalidOperationException(
                "Mapping/value conflict for " + row.LegacyId + "; no overwrite performed"
            );
    }
}
if (!verifyOnly)
{
    await db.SaveChangesAsync();
    await tx.CommitAsync();
}
else
    await tx.RollbackAsync();
Console.WriteLine(
    JsonSerializer.Serialize(
        new
        {
            mode = verifyOnly ? "verify" : "import",
            sourceRows = rows.Length,
            inserted,
            verified = rows.Length,
            sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source))),
        }
    )
);

record Row(string LegacyId, string UserId, string FullName, string Address, string Avatar);
