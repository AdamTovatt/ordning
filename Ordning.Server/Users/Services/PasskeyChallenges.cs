using System.Security.Cryptography;
using EasyReasy.Auth;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The challenges of the passkey ceremonies: each one the server sends, sealed with when it runs out and the
    /// account adding a passkey (no one for a sign-in) into the ceremony id the browser sends back with its
    /// answer. So the server holds nothing for a ceremony under way, and beginning a sign-in, which needs no
    /// account, cannot make it hold anything. A challenge is spent once an answer to it verifies, and remembered
    /// as spent until its ceremony would have run out, so it signs once; only an answer that verified is ever
    /// remembered. Sealed
    /// under a key the server makes as it starts, so a restart ends the few under way, each of which lives
    /// <see cref="Lifetime"/> at most.
    /// </summary>
    public sealed class PasskeyChallenges
    {
        /// <summary>How long a ceremony stays open; the options tell the browser the same.</summary>
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

        private readonly JsonSealer _sealer;
        private readonly object _gate = new object();

        // Each spent ceremony's challenge, until the ceremony would have run out.
        private readonly Dictionary<string, DateTimeOffset> _spent = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeyChallenges"/> class, with a sealing key of its own.
        /// </summary>
        /// <param name="timeProvider">The clock ceremonies run out by.</param>
        public PasskeyChallenges(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;

            byte[] key = RandomNumberGenerator.GetBytes(32);
            _sealer = new JsonSealer(key);
            CryptographicOperations.ZeroMemory(key);
        }

        /// <summary>
        /// Opens a ceremony with <paramref name="challenge"/>, for <paramref name="userId"/> or, when null, for a
        /// sign-in.
        /// </summary>
        /// <param name="challenge">The challenge the options carry.</param>
        /// <param name="userId">The account adding a passkey; null for a sign-in.</param>
        /// <returns>The ceremony's id.</returns>
        public string Open(string challenge, Guid? userId)
        {
            ArgumentException.ThrowIfNullOrEmpty(challenge);

            return _sealer.Seal(new SealedCeremony
            {
                Challenge = challenge,
                UserId = userId,
                ExpiresAt = _timeProvider.GetUtcNow() + Lifetime,
            });
        }

        /// <summary>
        /// The challenge of ceremony <paramref name="ceremonyId"/> if this server opened it for
        /// <paramref name="userId"/> (null for a sign-in) and it has not run out; else null. Whether an answer
        /// spent it already is <see cref="TrySpend"/>'s to say, once the answer in hand verifies: one gate, for an
        /// answer sent again and for two racing alike.
        /// </summary>
        /// <param name="ceremonyId">The ceremony's id, as the browser sent it back.</param>
        /// <param name="userId">The account the ceremony must be for; null for a sign-in.</param>
        /// <returns>The challenge, or null.</returns>
        public string? ChallengeOf(string ceremonyId, Guid? userId)
        {
            SealedCeremony? ceremony = Unseal(ceremonyId);
            return ceremony != null && ceremony.UserId == userId ? ceremony.Challenge : null;
        }

        /// <summary>
        /// Spends ceremony <paramref name="ceremonyId"/>, once an answer to it has verified.
        /// </summary>
        /// <param name="ceremonyId">The ceremony's id.</param>
        /// <returns>False, so that answer is refused, when another answer spent it first or it has run out since.</returns>
        public bool TrySpend(string ceremonyId)
        {
            SealedCeremony? ceremony = Unseal(ceremonyId);
            if (ceremony == null)
            {
                return false;
            }

            DateTimeOffset now = _timeProvider.GetUtcNow();
            lock (_gate)
            {
                foreach (KeyValuePair<string, DateTimeOffset> spent in _spent.Where(spent => spent.Value <= now).ToList())
                {
                    _spent.Remove(spent.Key);
                }

                return _spent.TryAdd(ceremony.Challenge, ceremony.ExpiresAt);
            }
        }

        private SealedCeremony? Unseal(string ceremonyId)
        {
            ArgumentNullException.ThrowIfNull(ceremonyId);

            SealedCeremony? ceremony = _sealer.Open<SealedCeremony>(ceremonyId);
            return ceremony != null && ceremony.ExpiresAt > _timeProvider.GetUtcNow() ? ceremony : null;
        }

        private sealed class SealedCeremony
        {
            public required string Challenge { get; init; }

            public required Guid? UserId { get; init; }

            public required DateTimeOffset ExpiresAt { get; init; }
        }
    }
}
