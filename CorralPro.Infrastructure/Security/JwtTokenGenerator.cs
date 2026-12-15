using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CorralPro.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CorralPro.Infrastructure.Security;

public sealed class JwtTokenGenerator(IConfiguration configuration) : IJwtTokenGenerator
{
    public string GenerateToken(Guid userId, Guid farmId, string email, string role)
    {
        var secret = configuration["JWT_SECRET"]
            ?? configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            var env = configuration["ASPNETCORE_ENVIRONMENT"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            if (!string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("JWT_SECRET environment variable is required outside Development.");
            }
            secret = "CorralPro_Dev_Only_Jwt_Secret_Key_Change_In_Prod_32Chars!";
        }
        var issuer = configuration["Jwt:Issuer"] ?? "CorralPro.Api";
        var audience = configuration["Jwt:Audience"] ?? "CorralPro.Clients";
        var expiryMinutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var mins) ? mins : 120;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("farm_id", farmId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(ClaimTypes.Role, role),
            new Claim("role", role)
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
