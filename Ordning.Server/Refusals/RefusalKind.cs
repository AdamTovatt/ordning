namespace Ordning.Server.Refusals
{
    /// <summary>
    /// What a <see cref="RefusalException"/> refuses, which decides how the web answers it
    /// (<c>ExceptionHandlingMiddleware</c>).
    /// </summary>
    public enum RefusalKind
    {
        /// <summary>A value the rules do not allow, such as a short password or an unknown role. Answered 400.</summary>
        Invalid,

        /// <summary>Nothing has the id asked for, such as an account, an item, or a passkey of the signed-in account. Answered 404.</summary>
        NotFound,

        /// <summary>The change clashes with what is stored, such as a taken email or an item already taken out. Answered 409.</summary>
        Conflict,

        /// <summary>
        /// A password or a passkey did not prove who the caller is. Answered 401 without a bearer challenge:
        /// EasyReasy.Auth's sign-in delay counts it as the guess it may be, and a signed-in browser, seeing no
        /// challenge, keeps its session.
        /// </summary>
        WrongCredential,
    }
}
