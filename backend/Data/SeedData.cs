using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using backend.Models;
using backend.Services;

namespace backend.Data;

public static class SeedData
{
    public static async Task SeedAsync(MongoDbContext context, IFieldProtector protector, ILogger logger, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var accounts = new[]
        {
            CreateUser("ravi.kumar", "Str0ng!Password-2026", Role.User, "12 Demo Road", "Bengaluru", "IN", "234567890123", "ABCDE1234F", "BTech", now, protector),
            CreateUser("admin.ums", "Admin!Password-2026", Role.Admin, "1 Admin Plaza", "Bengaluru", "IN", "345678901234", "BCDEF2345G", "MTech", now, protector)
        };

        foreach (var account in accounts)
        {
            var update = Builders<User>.Update
                .SetOnInsert(user => user.Username, account.Username)
                .SetOnInsert(user => user.PasswordHash, account.PasswordHash)
                .SetOnInsert(user => user.Role, account.Role)
                .SetOnInsert(user => user.Address, account.Address)
                .SetOnInsert(user => user.City, account.City)
                .SetOnInsert(user => user.Country, account.Country)
                .SetOnInsert(user => user.EncryptedAadhaarNumber, account.EncryptedAadhaarNumber)
                .SetOnInsert(user => user.AadhaarBlindIndex, account.AadhaarBlindIndex)
                .SetOnInsert(user => user.EncryptedPanNumber, account.EncryptedPanNumber)
                .SetOnInsert(user => user.PanBlindIndex, account.PanBlindIndex)
                .SetOnInsert(user => user.Education, account.Education)
                .SetOnInsert(user => user.IsActive, account.IsActive)
                .SetOnInsert(user => user.CreatedAt, account.CreatedAt)
                .SetOnInsert(user => user.UpdatedAt, account.UpdatedAt)
                .SetOnInsert(user => user.Version, account.Version)
                .SetOnInsert(user => user.RefreshSessions, account.RefreshSessions);

            var result = await context.Users.UpdateOneAsync(
                user => user.Username == account.Username,
                update,
                new UpdateOptions { IsUpsert = true },
                cancellationToken);

            if (result.UpsertedId is not null)
            {
                logger.LogInformation("Seeded development account {Username}", account.Username);
            }
        }
    }

    private static User CreateUser(string username, string password, Role role, string address, string city, string country, string aadhaar, string pan, string education, DateTime now, IFieldProtector protector) => new()
    {
        Username = username,
        PasswordHash = PasswordSecurity.Hash(password),
        Role = role,
        Address = address,
        City = city,
        Country = country,
        EncryptedAadhaarNumber = protector.Encrypt(aadhaar),
        AadhaarBlindIndex = protector.BlindIndex(aadhaar),
        EncryptedPanNumber = protector.Encrypt(pan),
        PanBlindIndex = protector.BlindIndex(pan),
        Education = education,
        IsActive = true,
        CreatedAt = now,
        UpdatedAt = now,
        Version = 1
    };
}
