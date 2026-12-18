using Ordning.Server.ByteShelf;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// The photo settings a test that registers the server's services or signs photo URLs gives it. No test reaches
    /// ByteShelf through them.
    /// </summary>
    public static class TestPhotoSettings
    {
        /// <summary>A shelf on a server no test reaches.</summary>
        public static readonly ByteShelfSettings ByteShelf = new ByteShelfSettings
        {
            Address = new Uri("https://byteshelf.example/"),
            Shelf = "ordning-test",
            Key = ByteShelfKey.Parse("bsk_tests-never-reach-byteshelf"),
        };

        /// <summary>A secret to sign photo URLs with.</summary>
        public const string PhotoUrlSigningKey = "a-photo-url-signing-key-for-the-tests-of-it";
    }
}
