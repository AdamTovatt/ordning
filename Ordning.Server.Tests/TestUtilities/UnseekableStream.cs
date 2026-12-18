namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// A stream that reads like any other but cannot seek, as a request body read straight from the network cannot.
    /// </summary>
    internal sealed class UnseekableStream : MemoryStream
    {
        public UnseekableStream(byte[] content)
            : base(content)
        {
        }

        public override bool CanSeek => false;
    }
}
