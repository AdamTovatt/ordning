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
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

        private RefreshTokenStore Store { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Store = new RefreshTokenStore(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task StoreAsync_ThenGetByTokenHashAsync_ReadsItBack()
        {
            StoredRefreshToken stored = Token("hash-1", "subject-1", "family-1");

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
            await Store.StoreAsync(Token("hash-1", "subject-1", "family-1"));

            bool first = await Store.MarkAsConsumedAsync("hash-1", Now);
            bool second = await Store.MarkAsConsumedAsync("hash-1", Now.AddSeconds(1));

            Assert.True(first);
            Assert.False(second);
            StoredRefreshToken? result = await Store.GetByTokenHashAsync("hash-1");
            Assert.NotNull(result);
            Assert.Equal(Now, result.ConsumedAt);
        }

        [Fact]
        public async Task InvalidateFamilyAsync_InvalidatesEveryTokenOfTheFamily_ConsumedOnesIncluded()
        {
            await Store.StoreAsync(Token("hash-1", "subject-1", "family-1"));
            await Store.MarkAsConsumedAsync("hash-1", Now);
            await Store.StoreAsync(Token("hash-2", "subject-1", "family-1"));
            await Store.StoreAsync(Token("hash-3", "subject-1", "family-2"));

            await Store.InvalidateFamilyAsync("family-1");

            Assert.True((await Store.GetByTokenHashAsync("hash-1"))!.IsInvalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-2"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-3"))!.IsInvalidated);
        }

        [Fact]
        public async Task InvalidateOtherFamiliesAsync_KeepsTheCallersFamilyAndCountsTheOthers()
        {
            await Store.StoreAsync(Token("hash-1", "subject-1", "family-1"));
            await Store.StoreAsync(Token("hash-2", "subject-1", "family-2"));
            await Store.StoreAsync(Token("hash-3", "subject-1", "family-3"));
            await Store.StoreAsync(Token("hash-4", "subject-2", "family-4"));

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
            await Store.StoreAsync(Token("hash-1", "subject-1", "family-1"));
            await Store.StoreAsync(Token("hash-2", "subject-1", "family-2"));
            await Store.StoreAsync(Token("hash-3", "subject-2", "family-3"));

            int invalidated = await Store.InvalidateAllFamiliesForUserAsync("subject-1");

            Assert.Equal(2, invalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-1"))!.IsInvalidated);
            Assert.True((await Store.GetByTokenHashAsync("hash-2"))!.IsInvalidated);
            Assert.False((await Store.GetByTokenHashAsync("hash-3"))!.IsInvalidated);
        }

        [Fact]
        public async Task DeleteExpiredTokensAsync_DeletesOnlyTheExpiredOnes()
        {
            await Store.StoreAsync(Token("expired", "subject-1", "family-1", expiresAt: Now.AddSeconds(-1)));
            await Store.StoreAsync(Token("live", "subject-1", "family-1", expiresAt: Now.AddSeconds(1)));

            int deleted = await Store.DeleteExpiredTokensAsync(Now);

            Assert.Equal(1, deleted);
            Assert.Null(await Store.GetByTokenHashAsync("expired"));
            Assert.NotNull(await Store.GetByTokenHashAsync("live"));
        }

        private static StoredRefreshToken Token(string tokenHash, string subject, string familyId, DateTime? expiresAt = null)
        {
            return new StoredRefreshToken
            {
                TokenHash = tokenHash,
                Subject = subject,
                AuthType = "user",
                FamilyId = familyId,
                CreatedAt = Now.AddMinutes(-1),
                ExpiresAt = expiresAt ?? Now.AddDays(30),
                ConsumedAt = null,
                IsInvalidated = false,
                SerializedClaims = "[{\"type\":\"session_started_at\",\"value\":\"1\"}]",
                SerializedRoles = "[\"write\"]",
            };
        }
    }
}
