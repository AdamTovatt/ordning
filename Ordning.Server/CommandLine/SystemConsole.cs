using System.Text;

namespace Ordning.Server.CommandLine
{
    /// <summary>
    /// The process's own terminal. Questions and refusals go to standard error, what was done to standard
    /// output, and a secret typed at the terminal is never echoed.
    /// </summary>
    public sealed class SystemConsole : ICommandConsole
    {
        /// <inheritdoc />
        public bool IsInputRedirected => Console.IsInputRedirected;

        /// <inheritdoc />
        public void WriteLine(string text)
        {
            Console.Out.WriteLine(text);
        }

        /// <inheritdoc />
        public void WriteError(string text)
        {
            Console.Error.WriteLine(text);
        }

        /// <inheritdoc />
        public string? ReadLine(string prompt)
        {
            Console.Error.Write(prompt);
            return Console.In.ReadLine();
        }

        /// <inheritdoc />
        public string? ReadSecret(string prompt)
        {
            Console.Error.Write(prompt);

            // Input from a pipe or a file has no echo to hide.
            if (Console.IsInputRedirected)
            {
                return Console.In.ReadLine();
            }

            StringBuilder typed = new StringBuilder();
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.Error.WriteLine();
                    return typed.ToString();
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (typed.Length > 0)
                    {
                        typed.Length--;
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    typed.Append(key.KeyChar);
                }
            }
        }
    }
}
