namespace Ordning.Server.CommandLine
{
    /// <summary>
    /// The two values a flag of a user command takes, such as <c>--set-roles &lt;email&gt; &lt;roles&gt;</c>
    /// (<see cref="CommandArguments.Pair"/>).
    /// </summary>
    /// <param name="First">The value right after the flag.</param>
    /// <param name="Second">The value after that.</param>
    public sealed record CommandArgumentPair(string First, string Second);
}
