using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Ordning.Server.Middleware;

namespace Ordning.Server.Tests.Middleware
{
    /// <summary>
    /// Unit tests for ReadFormBeforeBindingAttribute: which forms it reads, and what it leaves ExceptionHandlingMiddleware
    /// to answer.
    /// </summary>
    public class ReadFormBeforeBindingAttributeTests
    {
        private bool NextCalled { get; set; }

        [Fact]
        public async Task OnResourceExecutionAsync_WhenTheFormIsWithinTheLimit_GoesOnWithItRead()
        {
            // Arrange
            ResourceExecutingContext context = ContextFor("application/x-www-form-urlencoded", new MemoryStream(Encoding.ASCII.GetBytes("name=drill")));

            // Act
            await new ReadFormBeforeBindingAttribute().OnResourceExecutionAsync(context, NextAsync(context));

            // Assert
            Assert.Null(context.Result);
            Assert.True(NextCalled);
            Assert.True(context.HttpContext.Request.HasFormContentType);
            Assert.Equal("drill", context.HttpContext.Request.Form["name"].ToString());
        }

        [Fact]
        public async Task OnResourceExecutionAsync_WhenTheBodyIsNoForm_GoesOnWithoutReadingIt()
        {
            // Arrange
            ResourceExecutingContext context = ContextFor("application/json", new RefusingStream(StatusCodes.Status413PayloadTooLarge));

            // Act
            await new ReadFormBeforeBindingAttribute().OnResourceExecutionAsync(context, NextAsync(context));

            // Assert
            Assert.Null(context.Result);
            Assert.True(NextCalled);
        }

        [Theory]
        [InlineData(StatusCodes.Status413PayloadTooLarge)]
        [InlineData(StatusCodes.Status408RequestTimeout)]
        public async Task OnResourceExecutionAsync_WhenKestrelRefusesTheForm_ThrowsItsRefusalWithoutGoingOn(int statusCode)
        {
            // Arrange
            ResourceExecutingContext context = ContextFor("multipart/form-data; boundary=photo", new RefusingStream(statusCode));

            // Act & Assert
            BadHttpRequestException exception = await Assert.ThrowsAsync<BadHttpRequestException>(() => new ReadFormBeforeBindingAttribute().OnResourceExecutionAsync(context, NextAsync(context)));
            Assert.Equal(statusCode, exception.StatusCode);
            Assert.False(NextCalled);
        }

        [Theory]
        [InlineData("multipart/form-data; boundary=photo", "--photo\r\nContent-Disposition: form-data; name=\"photo\"; filename=\"drill.jpg\"\r\n\r\njpeg bytes, cut off")]
        [InlineData("multipart/form-data", "a multipart body with no boundary to split it by")]
        public async Task OnResourceExecutionAsync_WhenTheMultipartBodyDoesNotParse_ThrowsABadRequestWithoutGoingOn(string contentType, string body)
        {
            // Arrange
            ResourceExecutingContext context = ContextFor(contentType, new MemoryStream(Encoding.ASCII.GetBytes(body)));

            // Act & Assert
            BadHttpRequestException exception = await Assert.ThrowsAsync<BadHttpRequestException>(() => new ReadFormBeforeBindingAttribute().OnResourceExecutionAsync(context, NextAsync(context)));
            Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
            Assert.False(NextCalled);
        }

        private ResourceExecutionDelegate NextAsync(ResourceExecutingContext context)
        {
            return () =>
            {
                NextCalled = true;
                return Task.FromResult(new ResourceExecutedContext(context, context.Filters));
            };
        }

        private static ResourceExecutingContext ContextFor(string contentType, Stream body)
        {
            DefaultHttpContext httpContext = new DefaultHttpContext();
            httpContext.Request.Method = HttpMethods.Put;
            httpContext.Request.ContentType = contentType;
            httpContext.Request.Body = body;
            ActionContext actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
            return new ResourceExecutingContext(actionContext, new List<IFilterMetadata>(), new List<IValueProviderFactory>());
        }

        /// <summary>
        /// A body that Kestrel refuses as soon as it is read, as it refuses one past its request size limit.
        /// </summary>
        private sealed class RefusingStream : MemoryStream
        {
            private readonly int _statusCode;

            public RefusingStream(int statusCode)
            {
                _statusCode = statusCode;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new BadHttpRequestException("Kestrel refuses the body.", _statusCode);
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                throw new BadHttpRequestException("Kestrel refuses the body.", _statusCode);
            }

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                throw new BadHttpRequestException("Kestrel refuses the body.", _statusCode);
            }
        }
    }
}
