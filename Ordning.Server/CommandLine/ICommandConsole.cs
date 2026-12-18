namespace Ordning.Server.CommandLine
{
    /// <summary>
    /// The terminal a user command talks through to whoever runs it on the server.
    /// </summary>
    public interface ICommandConsole
    {
        /// <summary>
        /// Gets whether standard input is redirected (a pipe or a file), so nothing is typed at a terminal.
        /// </summary>
        bool IsInputRedirected { get; }

        /// <summary>
        /// Writes a line saying what the command did.
        /// </summary>
        /// <param name="text">The line.</param>
        void WriteLine(string text);

        /// <summary>
        /// Writes a line saying why the command was refused or how to run it.
        /// </summary>
        /// <param name="text">The line.</param>
        void WriteError(string text);

        /// <summary>
        /// Asks <paramref name="prompt"/> and answers the line typed, or null at the end of input.
        /// </summary>
        /// <param name="prompt">The question.</param>
        /// <returns>The line, or null.</returns>
        string? ReadLine(string prompt);

        /// <summary>
        /// Asks <paramref name="prompt"/> without showing what is typed, and answers it, or null at the end of input.
        /// </summary>
        /// <param name="prompt">The question.</param>
        /// <returns>What was typed, or null.</returns>
        string? ReadSecret(string prompt);
    }
}
