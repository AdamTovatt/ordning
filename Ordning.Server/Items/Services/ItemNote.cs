using Ordning.Server.Items.Exceptions;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// The rules for a note in an item's history: trimmed, and at most <see cref="MaxLength"/> characters.
    /// </summary>
    public static class ItemNote
    {
        /// <summary>The most characters a note holds: the width of <c>item_event.note</c>.</summary>
        public const int MaxLength = 1000;

        /// <summary>
        /// A note that may be left out, as taking an item out takes it.
        /// </summary>
        /// <param name="note">The note as given.</param>
        /// <returns>The note trimmed; null when none was given or it is blank.</returns>
        /// <exception cref="InvalidItemInputException">The note is longer than <see cref="MaxLength"/>.</exception>
        public static string? Optional(string? note)
        {
            if (string.IsNullOrWhiteSpace(note))
            {
                return null;
            }

            string trimmed = note.Trim();
            if (trimmed.Length > MaxLength)
            {
                throw new InvalidItemInputException($"A note can be at most {MaxLength} characters long.");
            }

            return trimmed;
        }

        /// <summary>
        /// A note that must be given, as a new note for a taken-out item is.
        /// </summary>
        /// <param name="note">The note as given.</param>
        /// <returns>The note trimmed.</returns>
        /// <exception cref="InvalidItemInputException">The note is missing, blank, or longer than <see cref="MaxLength"/>.</exception>
        public static string Required(string? note)
        {
            return Optional(note) ?? throw new InvalidItemInputException("A note is required.");
        }
    }
}
