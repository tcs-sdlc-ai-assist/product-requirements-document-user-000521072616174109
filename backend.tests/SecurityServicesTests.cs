using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using backend.Models;
using backend.Services;

namespace backend.tests;

public sealed class SecurityServicesTests
{
    [Fact]
    public void FieldProtector_EncryptsAndDecryptsWithoutExposingPlaintext()
    {
        var protector = new FieldProtector(CreateConfiguration());

        var ciphertext = protector.Encrypt("123456789012");

        Assert.NotEqual("123456789012", ciphertext);
        Assert.Equal("123456789012", protector.Decrypt(ciphertext));
        Assert.Equal("********9012", protector.MaskAadhaar("123456789012"));
        Assert.Equal("******1234", protector.MaskPan("ABCDE1234Z"));
        Assert.Equal(protector.BlindIndex("abcde1234z"), protector.BlindIndex(" ABCDE1234Z "));
    }

    [Fact]
    public void FieldProtector_RejectsTamperedCiphertext()
    {
        var protector = new FieldProtector(CreateConfiguration());
        var parts = protector.Encrypt("confidential").Split('.');
        parts[2] = Convert.ToBase64String(Encoding.UTF8.GetBytes("tampered-data"));

        Assert.Throws<CryptographicException>(() => protector.Decrypt(string.Join('.', parts)));
    }

    [Fact]
    public void PasswordSecurity_HashVerifiesOnlyTheOriginalPassword()
    {
        var hash = PasswordSecurity.Hash("Strong!Password2026");

        Assert.True(PasswordSecurity.Verify("Strong!Password2026", hash));
        Assert.False(PasswordSecurity.Verify("Strong!Password2027", hash));
        Assert.False(PasswordSecurity.Verify(string.Empty, hash));
    }

    [Fact]
    public void TokenService_IssuesTokenAcceptedByMatchingValidationParameters()
    {
        const string secret = "0123456789abcdef0123456789abcdef";
        var tokenService = new TokenService(CreateConfiguration(secret));
        var user = new User { Id = "507f1f77bcf86cd799439011", Username = "admin", Role = Role.Admin };

        var token = tokenService.CreateAccessToken(user, out var expiresAt);
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "user-management-api",
            ValidateAudience = true,
            ValidAudience = "user-management-spa",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ClockSkew = TimeSpan.Zero
        };

        var principal = new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);

        Assert.True(expiresAt > DateTime.UtcNow);
        Assert.Equal(user.Id, principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal(Role.Admin.ToString(), principal.FindFirst(ClaimTypes.Role)?.Value);
    }

    private static IConfiguration CreateConfiguration(string secret = "0123456789abcdef0123456789abcdef") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Encryption:Key"] = "test-encryption-key-not-for-production",
            ["Jwt:Secret"] = secret,
            ["Jwt:Issuer"] = "user-management-api",
            ["Jwt:Audience"] = "user-management-spa",
            ["Jwt:ExpiresMinutes"] = "15"
        })
        .Build();
}
