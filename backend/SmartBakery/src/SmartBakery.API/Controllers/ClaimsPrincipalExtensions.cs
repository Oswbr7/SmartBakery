using System.Security.Claims;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Acceso al usuario autenticado. Program.cs configura NameClaimType = "sub",
/// así que User.FindFirst("sub") es el Id del usuario (emitido por JwtTokenService).
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirst("sub")?.Value
            ?? throw new InvalidOperationException("The authenticated user has no 'sub' claim.");

        return Guid.Parse(value);
    }
}
