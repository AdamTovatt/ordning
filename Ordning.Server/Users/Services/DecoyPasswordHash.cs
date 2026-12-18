using System.Security.Cryptography;
using EasyReasy.Auth;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// A password hash no password is known to match, which a sign-in for an email with no password login is
    /// checked against. That sign-in then takes the hasher's time as one for a real account does, so how long a
    /// sign-in takes does not tell anyone which emails have accounts.
    /// </summary>
    public sealed class DecoyPasswordHash
    {
        private readonly Lazy<string> _hash;

        /// <summary>
        /// Initializes a new instance of the <see cref="DecoyPasswordHash"/> class.
        /// </summary>
        /// <param name="passwordHasher">The hasher real passwords are hashed with, so checking against the decoy
        /// costs what checking a real hash does.</param>
        public DecoyPasswordHash(IPasswordHasher passwordHasher)
        {
            // Hashed once, on the first sign-in that needs it, from a password nobody is given.
            _hash = new Lazy<string>(() => passwordHasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
        }

        /// <summary>Gets the hash.</summary>
        public string Value => _hash.Value;
    }
}
