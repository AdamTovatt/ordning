using Dapper;
using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for PasskeyRepository, and for the passkey clause of the session state it feeds.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class PasskeyRepositoryTests : UserAccountTestBase
    {
        private static readonly DateTimeOffset AddedAt = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

        private PasskeyRepository Repository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new PasskeyRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task InsertAsync_StoresThePasskeyExactly()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            StoredPasskey passkey = PasskeyOf(ada.Id, "credential-1") with { SignCount = uint.MaxValue, Transports = new[] { "internal", "hybrid" } };

            Assert.True(await Repository.InsertAsync(passkey));

            StoredPasskey? stored = await Repository.GetByCredentialIdAsync("credential-1");
            Assert.NotNull(stored);
            Assert.Equal(passkey.Id, stored.Id);
            Assert.Equal(ada.Id, stored.UserId);
            Assert.Equal("public-key", stored.PublicKey);
            Assert.Equal(uint.MaxValue, stored.SignCount);
            Assert.Equal(new[] { "internal", "hybrid" }, stored.Transports);
            Assert.Equal("Laptop", stored.Name);
            Assert.Equal(AddedAt, stored.CreatedAt);
            Assert.Null(stored.LastUsedAt);
        }

        [Fact]
        public async Task InsertAsync_WhenAnyAccountHasTheCredentialAlready_ReturnsFalse()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            await Repository.InsertAsync(PasskeyOf(ada.Id, "credential-1"));

            Assert.False(await Repository.InsertAsync(PasskeyOf(bea.Id, "credential-1")));

            Assert.Empty(await Repository.GetForUserAsync(bea.Id));
        }

        [Fact]
        public async Task GetForUserAsync_ReturnsOnlyTheAccountsOldestFirst()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            await Repository.InsertAsync(PasskeyOf(ada.Id, "later") with { CreatedAt = AddedAt.AddDays(1) });
            await Repository.InsertAsync(PasskeyOf(ada.Id, "earlier"));
            await Repository.InsertAsync(PasskeyOf(bea.Id, "bea's"));

            IReadOnlyList<StoredPasskey> passkeys = await Repository.GetForUserAsync(ada.Id);

            Assert.Equal(new[] { "earlier", "later" }, passkeys.Select(passkey => passkey.CredentialId));
        }

        [Fact]
        public async Task RenameAsync_RenamesOnlyTheAccountsOwnPasskey()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            StoredPasskey passkey = PasskeyOf(ada.Id, "credential-1");
            await Repository.InsertAsync(passkey);

            Assert.False(await Repository.RenameAsync(bea.Id, passkey.Id, "Stolen"));
            Assert.True(await Repository.RenameAsync(ada.Id, passkey.Id, "Phone"));

            Assert.Equal("Phone", (await Repository.GetByCredentialIdAsync("credential-1"))!.Name);
        }

        [Fact]
        public async Task DeleteAsync_RemovesOnlyTheAccountsOwnPasskey()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            StoredPasskey passkey = PasskeyOf(ada.Id, "credential-1");
            await Repository.InsertAsync(passkey);

            Assert.False(await Repository.DeleteAsync(bea.Id, passkey.Id));
            Assert.NotNull(await Repository.GetByCredentialIdAsync("credential-1"));

            Assert.True(await Repository.DeleteAsync(ada.Id, passkey.Id));
            Assert.Null(await Repository.GetByCredentialIdAsync("credential-1"));
        }

        [Fact]
        public async Task DeleteAllForUserAsync_RemovesEveryPasskeyOfTheAccountAndNoOther()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            await Repository.InsertAsync(PasskeyOf(ada.Id, "one"));
            await Repository.InsertAsync(PasskeyOf(ada.Id, "two"));
            await Repository.InsertAsync(PasskeyOf(bea.Id, "bea's"));

            Assert.Equal(2, await Repository.DeleteAllForUserAsync(ada.Id));

            Assert.Empty(await Repository.GetForUserAsync(ada.Id));
            Assert.Single(await Repository.GetForUserAsync(bea.Id));
        }

        [Fact]
        public async Task RecordSignInAsync_SetsWhenAndNeverMovesTheCounterBack()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            StoredPasskey passkey = PasskeyOf(ada.Id, "credential-1") with { SignCount = 5 };
            await Repository.InsertAsync(passkey);

            await Repository.RecordSignInAsync(passkey.Id, 9, AddedAt.AddDays(2));
            await Repository.RecordSignInAsync(passkey.Id, 7, AddedAt.AddDays(3));

            StoredPasskey stored = (await Repository.GetByCredentialIdAsync("credential-1"))!;
            Assert.Equal(9u, stored.SignCount);
            Assert.Equal(AddedAt.AddDays(3), stored.LastUsedAt);
        }

        [Fact]
        public async Task GetSessionStateAsync_SaysWhetherTheSessionsPasskeyIsStillTheAccounts()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            User bea = await CreateAccountAsync("bea@example.com");
            StoredPasskey adas = PasskeyOf(ada.Id, "ada's");
            StoredPasskey beas = PasskeyOf(bea.Id, "bea's");
            await Repository.InsertAsync(adas);
            await Repository.InsertAsync(beas);

            Assert.False((await AccountRepository.GetSessionStateAsync(ada.Id, sessionFamilyId: null, sessionPasskeyId: null))!.SessionPasskeyRemoved);
            Assert.False((await AccountRepository.GetSessionStateAsync(ada.Id, sessionFamilyId: null, adas.Id))!.SessionPasskeyRemoved);
            Assert.True((await AccountRepository.GetSessionStateAsync(ada.Id, sessionFamilyId: null, beas.Id))!.SessionPasskeyRemoved);
            Assert.True((await AccountRepository.GetSessionStateAsync(ada.Id, sessionFamilyId: null, Guid.NewGuid()))!.SessionPasskeyRemoved);

            await Repository.DeleteAsync(ada.Id, adas.Id);

            Assert.True((await AccountRepository.GetSessionStateAsync(ada.Id, sessionFamilyId: null, adas.Id))!.SessionPasskeyRemoved);
        }

        [Fact]
        public async Task Passkeys_GoWithTheirAccount()
        {
            User ada = await CreateAccountAsync("ada@example.com");
            await Repository.InsertAsync(PasskeyOf(ada.Id, "credential-1"));

            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                await session.Connection.ExecuteAsync("DELETE FROM user_account WHERE id = @id", new { id = ada.Id });
            }

            Assert.Null(await Repository.GetByCredentialIdAsync("credential-1"));
        }

        private async Task<User> CreateAccountAsync(string email)
        {
            return await AccountRepository.CreateAsync(email, email.Split('@')[0], new[] { UserRole.Write });
        }

        private static StoredPasskey PasskeyOf(Guid userId, string credentialId)
        {
            return new StoredPasskey
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                CredentialId = credentialId,
                PublicKey = "public-key",
                SignCount = 0,
                Transports = null,
                Name = "Laptop",
                CreatedAt = AddedAt,
            };
        }
    }
}
