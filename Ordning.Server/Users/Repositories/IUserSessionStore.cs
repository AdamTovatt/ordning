namespace Ordning.Server.Users.Repositories
{
    /// <summary>
    /// What Ordning does with the stored refresh tokens beyond EasyReasy.Auth's <c>IRefreshTokenStore</c>:
    /// saying whether a session has ended, ending every session of an account but one, and sweeping the expired
    /// tokens.
    /// </summary>
    public interface IUserSessionStore
    {
        /// <summary>
        /// Whether refresh-token family <paramref name="familyId"/>, a session, has ended: it has been invalidated,
        /// or none of its tokens is left, whether they expired and were swept or there never were any.
        /// </summary>
        /// <param name="familyId">The family's id, as the session's access token names it.</param>
        /// <returns>True when the session has ended.</returns>
        Task<bool> FamilyEndedAsync(string familyId);

        /// <summary>
        /// Invalidates every refresh-token family of <paramref name="subject"/> except
        /// <paramref name="keepFamilyId"/>, so each of the account's other sessions ends at its next request.
        /// It commits on its own, never inside a longer transaction: a refresh racing it reads its family again
        /// once its new token is stored, and must find it invalidated by then.
        /// </summary>
        /// <param name="subject">The account's subject.</param>
        /// <param name="keepFamilyId">The family to leave alone, the caller's own; null to leave none.</param>
        /// <returns>How many families were invalidated.</returns>
        Task<int> InvalidateOtherFamiliesAsync(string subject, string? keepFamilyId);

        /// <summary>
        /// Deletes every refresh token that expired before <paramref name="expiredBefore"/>, whatever its state.
        /// Safe beside another sweep at the same time.
        /// </summary>
        /// <param name="expiredBefore">The UTC time the tokens are compared with.</param>
        /// <returns>How many tokens were deleted.</returns>
        Task<int> DeleteExpiredTokensAsync(DateTime expiredBefore);
    }
}
