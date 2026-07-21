using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using backend.Models;

namespace backend.Services;

public interface IFieldProtector
{
    string Encrypt(string plaintext);
    string Decrypt(string ciphertext);
    string BlindIndex(string value);
    string MaskAadhaar(string value);
    string MaskPan(string value);
}

public sealed class FieldProtector : IFieldProtector
{
    private readonly byte[] _encryptionKey;
    private readonly byte[] _blindIndexKey;

    public FieldProtector(IConfiguration configuration)
    {
        var configuredKey = configuration["Encryption:Key"];
        if (string.IsNullOrWhiteSpace(configuredKey)) throw new InvalidOperationException("Encryption:Key must be configured.");
        _encryptionKey = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
        _blindIndexKey = SHA256.HashData(Encoding.UTF8.GetBytes("blind-index:" + configuredKey));
    }

    public string Encrypt(string plaintext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_encryptionKey, tagSizeInBytes: 16);
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);
        return Convert.ToBase64String(nonce) + "." + Convert.ToBase64String(tag) + "." + Convert.ToBase64String(ciphertext);
    }

    public string Decrypt(string ciphertext)
    {
        var parts = ciphertext.Split('.', StringSplitOptions.None);
        if (parts.Length != 3) throw new CryptographicException("Encrypted field format is invalid.");
        var nonce = Convert.FromBase64String(parts[0]);
        var tag = Convert.FromBase64String(parts[1]);
        var encrypted = Convert.FromBase64String(parts[2]);
        if (nonce.Length != 12 || tag.Length != 16) throw new CryptographicException("Encrypted field format is invalid.");
        var plaintext = new byte[encrypted.Length];
        using var aes = new AesGcm(_encryptionKey, tagSizeInBytes: 16);
        aes.Decrypt(nonce, encrypted, tag, plaintext);
        return Encoding.UTF8.GetString(plaintext);
    }

    public string BlindIndex(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return Convert.ToHexString(HMACSHA256.HashData(_blindIndexKey, Encoding.UTF8.GetBytes(value.Trim().ToUpperInvariant())));
    }

    public string MaskAadhaar(string value) => value.Length == 12 ? "********" + value[^4..] : throw new ArgumentException("Aadhaar must have 12 digits.", nameof(value));
    public string MaskPan(string value) => value.Length == 10 ? "******" + value[^4..] : throw new ArgumentException("PAN must have 10 characters.", nameof(value));
}

public static class PasswordSecurity
{
    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);
    public static bool Verify(string password, string passwordHash) => !string.IsNullOrWhiteSpace(password) && !string.IsNullOrWhiteSpace(passwordHash) && BCrypt.Net.BCrypt.Verify(password, passwordHash);
}

public interface ITokenService
{
    string CreateAccessToken(User user, out DateTime expiresAt);
    string CreateRefreshToken();
    string HashRefreshToken(string refreshToken);
}

public sealed class TokenService : ITokenService
{
    private readonly byte[] _jwtKey;
    private readonly byte[] _refreshHashKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expiresMinutes;

    public TokenService(IConfiguration configuration)
    {
        var secret = configuration["Jwt:Secret"];
        _issuer = configuration["Jwt:Issuer"] ?? throw new InvalidOperationException("Jwt:Issuer must be configured.");
        _audience = configuration["Jwt:Audience"] ?? throw new InvalidOperationException("Jwt:Audience must be configured.");
        _expiresMinutes = int.TryParse(configuration["Jwt:ExpiresMinutes"], out var minutes) && minutes > 0 ? minutes : throw new InvalidOperationException("Jwt:ExpiresMinutes must be positive.");
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32) throw new InvalidOperationException("Jwt:Secret must contain at least 32 bytes.");
        _jwtKey = Encoding.UTF8.GetBytes(secret);
        _refreshHashKey = SHA256.HashData(Encoding.UTF8.GetBytes("refresh:" + secret));
    }

    public string CreateAccessToken(User user, out DateTime expiresAt)
    {
        expiresAt = DateTime.UtcNow.AddMinutes(_expiresMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim("username", user.Username),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _issuer,
            Audience = _audience,
            NotBefore = DateTime.UtcNow,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(_jwtKey), SecurityAlgorithms.HmacSha256)
        };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityTokenHandler().CreateToken(descriptor));
    }

    public string CreateRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    public string HashRefreshToken(string refreshToken) => Convert.ToHexString(HMACSHA256.HashData(_refreshHashKey, Encoding.UTF8.GetBytes(refreshToken)));
}
