using System.ComponentModel.DataAnnotations;

namespace LoanDesk.Api.Auth;

/// <summary>
/// Bound from the "Jwt" configuration section. The signing key is a secret:
/// it comes from user-secrets locally and from App Service configuration /
/// Key Vault in Azure - never from appsettings.json.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 key; at least 32 characters (256 bits).</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; init; } = 60;
}
