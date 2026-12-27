namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Every test class that writes accounts or refresh tokens, run one at a time: the last-admin rule counts
    /// every admin in the database, and the sessions' tests commit what they write, so two classes at once
    /// would see each other's rows.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public static class UserAccountsCollection
    {
        /// <summary>The collection's name, for <c>[Collection]</c>.</summary>
        public const string Name = "UserAccounts";
    }
}
