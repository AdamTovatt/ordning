using System.Security.Claims;
using EasyReasy.Auth;

namespace Ordning.Server.Auth
{
    /// <summary>
    /// The refresh-token family an access token names: EasyReasy.Auth's family id claim, which it puts on every
    /// access token it issues. Read here alone, for the session check and for the endpoints that act on the
    /// caller's own session.
    /// </summary>
    public static class SessionFamilyClaim
    {
        /// <summary>
        /// The family the access token carrying <paramref name="claims"/> belongs to; null when they name none.
        /// </summary>
        /// <param name="claims">The claims of an access token.</param>
        /// <returns>The family's id, or null.</returns>
        public static string? Of(IEnumerable<Claim> claims)
        {
            string? familyId = claims.FirstOrDefault(claim => claim.Type == EasyReasyClaimTypes.RefreshFamilyId)?.Value;
            return string.IsNullOrWhiteSpace(familyId) ? null : familyId;
        }
    }
}
