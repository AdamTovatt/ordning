namespace Ordning.Server.CommandLine
{
    /// <summary>
    /// The arguments of one of the server's commands (such as <c>Users/Commands/UserCommand</c>), taken flag by
    /// flag; <see cref="AllTaken"/> then says whether they were well formed with nothing left over.
    /// </summary>
    public sealed class CommandArguments
    {
        private readonly List<string> _left;
        private bool _wellFormed = true;

        /// <summary>
        /// Initializes a new instance of the <see cref="CommandArguments"/> class.
        /// </summary>
        /// <param name="args">The process's arguments.</param>
        public CommandArguments(IReadOnlyList<string> args)
        {
            _left = new List<string>(args);
        }

        /// <summary>Whether every argument was taken, and every flag that takes a value had one.</summary>
        public bool AllTaken => _wellFormed && _left.Count == 0;

        /// <summary>
        /// The value after <paramref name="flag"/>, taking both; null when the flag is not there or has no value.
        /// An empty string is a value: <c>--set-roles a@b.se ""</c> clears the roles.
        /// </summary>
        /// <param name="flag">The flag, such as <c>--name</c>.</param>
        /// <returns>The flag's value, or null.</returns>
        public string? Value(string flag)
        {
            int at = _left.IndexOf(flag);
            if (at < 0)
            {
                return null;
            }

            if (at + 1 >= _left.Count || _left[at + 1].StartsWith("--", StringComparison.Ordinal))
            {
                _wellFormed = false;
                _left.RemoveAt(at);
                return null;
            }

            string value = _left[at + 1];
            _left.RemoveRange(at, 2);
            return value;
        }

        /// <summary>
        /// The two values after <paramref name="flag"/>, taking all three; null when the flag is not there or
        /// lacks either.
        /// </summary>
        /// <param name="flag">The flag, such as <c>--set-roles</c>.</param>
        /// <returns>The flag's two values, or null.</returns>
        public CommandArgumentPair? Pair(string flag)
        {
            int at = _left.IndexOf(flag);
            if (at < 0)
            {
                return null;
            }

            if (at + 2 >= _left.Count || _left[at + 1].StartsWith("--", StringComparison.Ordinal) || _left[at + 2].StartsWith("--", StringComparison.Ordinal))
            {
                _wellFormed = false;
                _left.RemoveRange(at, Math.Min(3, _left.Count - at));
                return null;
            }

            CommandArgumentPair pair = new CommandArgumentPair(_left[at + 1], _left[at + 2]);
            _left.RemoveRange(at, 3);
            return pair;
        }
    }
}
