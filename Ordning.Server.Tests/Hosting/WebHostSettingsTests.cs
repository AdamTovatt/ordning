using System.Net;
using EasyReasy.EnvironmentVariables;
using Ordning.Server.Hosting;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Hosting
{
    /// <summary>
    /// Unit tests for WebHostSettings.FromEnvironment, which sets the process's environment variables and puts each one
    /// back as it was.
    /// </summary>
    [Collection(ProcessEnvironmentCollection.Name)]
    public sealed class WebHostSettingsTests : IDisposable
    {
        private readonly Dictionary<string, string?> _valuesBefore = new Dictionary<string, string?>();

        [Fact]
        public void FromEnvironment_WithEveryVariableSet_ReadsEachIntoItsOwnSetting()
        {
            // Arrange: a different value in each, so a setting read from another variable shows.
            Set(EnvironmentVariables.DatabaseConnectionString, "Host=database.example;Database=ordning");
            Set(EnvironmentVariables.JwtSecret, "a-jwt-secret-for-the-tests-of-the-settings");
            Set(EnvironmentVariables.TrustedProxyAddresses, "127.0.0.1,192.0.2.10");
            Set(EnvironmentVariables.AppBaseUrl, "https://ordning.example");
            Set(EnvironmentVariables.ByteShelfUrl, "https://byteshelf.example/");
            Set(EnvironmentVariables.ByteShelfShelf, "ordning-settings");
            Set(EnvironmentVariables.ByteShelfKey, "bsk_settings-key");
            Set(EnvironmentVariables.PhotoUrlSigningKey, "a-photo-url-signing-key-for-the-tests-of-the-settings");

            // Act
            WebHostSettings settings = WebHostSettings.FromEnvironment();

            // Assert
            Assert.Equal("Host=database.example;Database=ordning", settings.DatabaseConnectionString);
            Assert.Equal("a-jwt-secret-for-the-tests-of-the-settings", settings.JwtSecret);
            Assert.Equal(new[] { IPAddress.Parse("127.0.0.1"), IPAddress.Parse("192.0.2.10") }, settings.TrustedProxies);
            Assert.Equal(new Uri("https://ordning.example"), settings.AppBaseUrl);
            Assert.Equal(new Uri("https://byteshelf.example/"), settings.ByteShelf.Address);
            Assert.Equal("ordning-settings", settings.ByteShelf.Shelf);
            Assert.Equal("bsk_settings-key", settings.ByteShelf.Key.Secret);
            Assert.Equal("a-photo-url-signing-key-for-the-tests-of-the-settings", settings.PhotoUrlSigningKey);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            foreach (KeyValuePair<string, string?> valueBefore in _valuesBefore)
            {
                Environment.SetEnvironmentVariable(valueBefore.Key, valueBefore.Value);
            }
        }

        private void Set(VariableName variable, string value)
        {
            _valuesBefore.TryAdd(variable.Name, Environment.GetEnvironmentVariable(variable.Name));
            Environment.SetEnvironmentVariable(variable.Name, value);
        }
    }
}
