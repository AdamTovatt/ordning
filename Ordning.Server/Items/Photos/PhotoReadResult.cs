namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The result of asking for an item's photo in one size: <see cref="PhotoReady"/>, <see cref="PhotoNotReady"/>,
    /// <see cref="PhotoMissing"/> or <see cref="PhotoLinkRefused"/>.
    /// </summary>
    public abstract class PhotoReadResult
    {
        private protected PhotoReadResult()
        {
        }
    }
}
