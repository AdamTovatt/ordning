using Ordning.Server.CommandLine;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// A terminal for a user command's tests: answers each question with the next line given, null once they
    /// run out, and keeps everything written.
    /// </summary>
    public sealed class ScriptedConsole : ICommandConsole
    {
        private readonly Queue<string> _answers;

        /// <summary>
        /// Initializes a new instance of the <see cref="ScriptedConsole"/> class.
        /// </summary>
        /// <param name="answers">The lines answered, in order.</param>
        public ScriptedConsole(params string[] answers)
        {
            _answers = new Queue<string>(answers);
        }

        /// <inheritdoc />
        public bool IsInputRedirected { get; init; }

        /// <summary>Gets what was written to standard output.</summary>
        public List<string> Output { get; } = new List<string>();

        /// <summary>Gets what was written to standard error.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Gets how many questions were asked.</summary>
        public int Questions { get; private set; }

        /// <inheritdoc />
        public void WriteLine(string text)
        {
            Output.Add(text);
        }

        /// <inheritdoc />
        public void WriteError(string text)
        {
            Errors.Add(text);
        }

        /// <inheritdoc />
        public string? ReadLine(string prompt)
        {
            return Next();
        }

        /// <inheritdoc />
        public string? ReadSecret(string prompt)
        {
            return Next();
        }

        private string? Next()
        {
            Questions++;
            return _answers.Count > 0 ? _answers.Dequeue() : null;
        }
    }
}
