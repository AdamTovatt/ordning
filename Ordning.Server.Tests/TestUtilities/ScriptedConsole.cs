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
        private readonly List<string> _output = new List<string>();
        private readonly List<string> _errors = new List<string>();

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
        public IReadOnlyList<string> Output => _output;

        /// <summary>Gets what was written to standard error.</summary>
        public IReadOnlyList<string> Errors => _errors;

        /// <summary>Gets how many questions were asked with what is typed kept off the screen (<see cref="ReadSecret"/>).</summary>
        public int HiddenQuestions { get; private set; }

        /// <summary>Gets how many questions were asked with what is typed shown (<see cref="ReadLine"/>).</summary>
        public int ShownQuestions { get; private set; }

        /// <summary>Gets how many questions were asked, either way.</summary>
        public int Questions => HiddenQuestions + ShownQuestions;

        /// <inheritdoc />
        public void WriteLine(string text)
        {
            _output.Add(text);
        }

        /// <inheritdoc />
        public void WriteError(string text)
        {
            _errors.Add(text);
        }

        /// <inheritdoc />
        public string? ReadLine(string prompt)
        {
            ShownQuestions++;
            return Next();
        }

        /// <inheritdoc />
        public string? ReadSecret(string prompt)
        {
            HiddenQuestions++;
            return Next();
        }

        private string? Next()
        {
            return _answers.Count > 0 ? _answers.Dequeue() : null;
        }
    }
}
