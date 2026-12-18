using Microsoft.Extensions.Time.Testing;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for PasskeyChallenges: whose a ceremony is, how long it is open, and that its challenge is
    /// spent once.
    /// </summary>
    public class PasskeyChallengesTests
    {
        private const string Challenge = "a-challenge";

        private FakeTimeProvider Clock { get; } = new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
        private PasskeyChallenges Challenges { get; }

        public PasskeyChallengesTests()
        {
            Challenges = new PasskeyChallenges(Clock);
        }

        [Fact]
        public void ChallengeOf_ForTheAccountItWasOpenedFor_IsItsChallenge()
        {
            Guid userId = Guid.NewGuid();

            string ceremonyId = Challenges.Open(Challenge, userId);

            Assert.Equal(Challenge, Challenges.ChallengeOf(ceremonyId, userId));
        }

        [Fact]
        public void ChallengeOf_ForAnotherAccountOrASignIn_IsNull()
        {
            string ceremonyId = Challenges.Open(Challenge, Guid.NewGuid());

            Assert.Null(Challenges.ChallengeOf(ceremonyId, Guid.NewGuid()));
            Assert.Null(Challenges.ChallengeOf(ceremonyId, userId: null));
        }

        [Fact]
        public void ChallengeOf_ASignInCeremony_IsItsChallengeForASignInAndNullForAnAccount()
        {
            string ceremonyId = Challenges.Open(Challenge, userId: null);

            Assert.Equal(Challenge, Challenges.ChallengeOf(ceremonyId, userId: null));
            Assert.Null(Challenges.ChallengeOf(ceremonyId, Guid.NewGuid()));
        }

        [Fact]
        public void ChallengeOf_OnceTheCeremonyHasRunOut_IsNull()
        {
            string ceremonyId = Challenges.Open(Challenge, userId: null);

            Clock.Advance(PasskeyChallenges.Lifetime);

            Assert.Null(Challenges.ChallengeOf(ceremonyId, userId: null));
        }

        [Fact]
        public void ChallengeOf_AnIdAnotherServerSealedOrNoneAtAll_IsNull()
        {
            string elsewhere = new PasskeyChallenges(Clock).Open(Challenge, userId: null);

            Assert.Null(Challenges.ChallengeOf(elsewhere, userId: null));
            Assert.Null(Challenges.ChallengeOf("not-a-ceremony", userId: null));
        }

        [Fact]
        public void TrySpend_SpendsAChallengeOnce()
        {
            string ceremonyId = Challenges.Open(Challenge, userId: null);

            Assert.True(Challenges.TrySpend(ceremonyId));
            Assert.False(Challenges.TrySpend(ceremonyId));
        }

        [Fact]
        public void TrySpend_OnceTheCeremonyHasRunOut_IsFalse()
        {
            string ceremonyId = Challenges.Open(Challenge, userId: null);

            Clock.Advance(PasskeyChallenges.Lifetime);

            Assert.False(Challenges.TrySpend(ceremonyId));
        }
    }
}
