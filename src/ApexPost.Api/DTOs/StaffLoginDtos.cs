using System.ComponentModel.DataAnnotations;

namespace ApexPost.Api.DTOs;

/// <summary>Credentials for <c>POST /auth/login</c>.</summary>
public sealed class StaffLoginRequest
{
    /// <summary>Staff e-mail address.</summary>
    [Required, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Staff password. Never logged.</summary>
    [Required, StringLength(256)]
    public string Password { get; init; } = string.Empty;
}
