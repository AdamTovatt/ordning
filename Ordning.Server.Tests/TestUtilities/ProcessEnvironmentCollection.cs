namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Every test class that sets the test process's environment variables, run alone: every other test in the process,
    /// the database fixture's reading of its connection string among them, would see what it set.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public static class ProcessEnvironmentCollection
    {
        /// <summary>The collection's name, for <c>[Collection]</c>.</summary>
        public const string Name = "ProcessEnvironment";
    }
}
