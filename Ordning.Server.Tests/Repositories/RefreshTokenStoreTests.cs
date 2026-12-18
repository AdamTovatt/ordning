using EasyReasy.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for RefreshTokenStore. Each method commits on its own, as EasyReasy.Auth calls them.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class RefreshTokenStoreTests : UserAccountTestBase
    {
        private RefreshTokenStore Store { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Store = TokenStore;
        }

        [Fact]
        public async Task StoreAsync_ThenGetByTokenHashAsync_ReadsItBack()
        {
            StoredRefreshToken stored = RefreshToken(
                "hash-1",
                "subject-1",
                "family-1",
                serializedClaims: "[{\"type\":\"passkey_id\",\"value\":\"6f1c2a9e-0b7d-4c55-9a43-2e8f5d1b7c60\"}]");

            await Store.StoreAsync(stored);
            StoredRefreshToken? result = await Store.GetByTokenHashAsync("hash-1");

            Assert.NotNull(result);
            Assert.Equal("subject-1", result.Subject);
            Assert.Equal("user", result.AuthType);
            Assert.Equal("family-1", result.FamilyId);
            Assert.Equal(stored.CreatedAt, result.CreatedAt);
            Assert.Equal(stored.ExpiresAt, result.ExpiresAt);
            Assert.Null(result.ConsumedAt);
            Assert.False(result.IsInvalidated);
            Assert.Equal(stored.SerializedClaims, result.SerializedClaims);
            Assert.Equal(stored.SerializedRoles, result.SerializedRoles);
        }

        [Fact]
        public async Task MarkAsConsumedAsync_OnlyTheFirstCallerConsumesIt()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));

            bool first = await Store.MarkAsConsumedAsync("hash-1", TokenTime);
            bool second = await Store.MarkAsConsumedAsync("hash-1", TokenTime.AddSeconds(1));

            Assert.True(first);
            Assert.False(second);
            StoredRefreshToken? result = await Store.GetByTokenHashAsync("hash-1");
            Assert.NotNull(result);
            Assert.Equal(TokenTime, result.ConsumedAt);
        }

        [Fact]
        public async Task FamilyEndedAsync_WhenTheFamilyStands_IsFalse()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.MarkAsConsumedAsync("hash-1", TokenTime);
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-1"));

            Assert.False(await Store.FamilyEndedAsync("family-1"));
        }

        [Fact]
        public async Task FamilyEndedAsync_WhenTheFamilyIsInvalidated_IsTrue_AndForNoOther()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-2"));

            await Store.InvalidateFamilyAsync("family-1");

            Assert.True(await Store.FamilyEndedAsync("family-1"));
            Assert.False(await Store.FamilyEndedAsync("family-2"));
        }

        [Fact]
        public async Task FamilyEndedAsync_WhenARefreshStoredATokenAfterTheFamilyWasInvalidated_IsTrue()
        {
            // A refresh racing the invalidation stores its new token standing, then reads its family again and
            // invalidates the new one too; until it does, the family has ended all the same.
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.InvalidateFamilyAsync("family-1");
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-1"));

            Assert.True(await Store.FamilyEndedAsync("family-1"));
        }

        [Fact]
        public async Task FamilyEndedAsync_WhenTheFamilyHasNoTokens_IsTrue()
        {
            Assert.True(await Store.FamilyEndedAsync("family-swept"));
        }

        [Fact]
        public async Task InvalidateFamilyAsync_InvalidatesEveryTokenOfTheFamily_ConsumedOnesIncluded()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.MarkAsConsumedAsync("hash-1", TokenTime);
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-1"));
            await Store.StoreAsync(RefreshToken("hash-3", "subject-1", "family-2"));

            await Store.InvalidateFamilyAsync("family-1");

            Assert.True((await Store.GetByTokenHashAsync("hash-1"))!.IsInvalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-2"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-3"))!.IsInvalidated);
        }

        [Fact]
        public async Task InvalidateOtherFamiliesAsync_KeepsTheCallersFamilyAndCountsTheOthers()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-2"));
            await Store.StoreAsync(RefreshToken("hash-3", "subject-1", "family-3"));
            await Store.StoreAsync(RefreshToken("hash-4", "subject-2", "family-4"));

            int invalidated = await Store.InvalidateOtherFamiliesAsync("subject-1", "family-2");

            Assert.Equal(2, invalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-1"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-2"))!.IsInvalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-3"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-4"))!.IsInvalidated);
        }

        [Fact]
        public async Task InvalidateAllFamiliesForUserAsync_InvalidatesOnlyThatSubjectsFamilies()
        {
            await Store.StoreAsync(RefreshToken("hash-1", "subject-1", "family-1"));
            await Store.StoreAsync(RefreshToken("hash-2", "subject-1", "family-2"));
            await Store.StoreAsync(RefreshToken("hash-3", "subject-2", "family-3"));

            int invalidated = await Store.InvalidateAllFamiliesForUserAsync("subject-1");

            Assert.Equal(2, invalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-1"))!.IsInvalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-2"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-3"))!.IsInvalidated);
        }

        [Fact]
        public async Task DeleteExpiredTokensAsync_DeletesOnlyTheExpiredOnes()
        {
            await Store.StoreAsync(RefreshToken("expired", "subject-1", "family-1", expiresAt: TokenTime.AddSeconds(-1)));
            await Store.StoreAsync(RefreshToken("live", "subject-1", "family-1", expiresAt: TokenTime.AddSeconds(1)));

            int deleted = await Store.DeleteExpiredTokensAsync(TokenTime);

            Assert.Equal(1, deleted);
            Assert.Null(await Store.GetByTokenHashAsync("expired"));
            Assert.NotNull(await Store.GetByTokenHashAsync("live"));
        }
    }
}
