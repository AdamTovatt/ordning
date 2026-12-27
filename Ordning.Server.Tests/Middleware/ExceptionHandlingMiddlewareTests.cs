using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using Ordning.Server.Auth;
using Ordning.Server.ByteShelf;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Middleware;
using Ordning.Server.Refusals;
using Ordning.Server.Users.Exceptions;

namespace Ordning.Server.Tests.Middleware
{
    /// <summary>
    /// Unit tests for the statuses ExceptionHandlingMiddleware answers the account exceptions with, each refusal
    /// by its kind, and which of its 401s tell the browser its session is over; for a request body refused while
    /// it was read; for ByteShelf not answering; and for the requests it leaves unanswered: one whose caller went
    /// away, and one whose response has started.
    /// </summary>
    public class ExceptionHandlingMiddlewareTests
    {
        public static TheoryData<RefusalException, HttpStatusCode> Refusals { get; } = new TheoryData<RefusalException, HttpStatusCode>
        {
            { new InvalidUserInputException("A display name is required."), HttpStatusCode.BadRequest },
            { new UserNotFoundException(), HttpStatusCode.NotFound },
            { new PasskeyNotFoundException(), HttpStatusCode.NotFound },
            { new DuplicateEmailException("ada@example.com"), HttpStatusCode.Conflict },
            { new DuplicatePasskeyException(), HttpStatusCode.Conflict },
            { new LastAdminException(), HttpStatusCode.Conflict },
            { new InvalidItemInputException("A note is required."), HttpStatusCode.BadRequest },
            { new ItemNotFoundException(Guid.NewGuid()), HttpStatusCode.NotFound },
            { new ItemAlreadyTakenOutException(), HttpStatusCode.Conflict },
            { new ItemNotTakenOutException(), HttpStatusCode.Conflict },
            { new ItemChangedConcurrentlyException(), HttpStatusCode.Conflict },
        };

        [Theory]
        [MemberData(nameof(Refusals))]
        public async Task InvokeAsync_WhenARefusalIsThrown_AnswersTheStatusOfTheKindWithTheMessage(RefusalException refusal, HttpStatusCode expected)
        {
            HttpContext context = await AnswerAsync(refusal);

            Assert.Equal((int)expected, context.Response.StatusCode);
            Assert.Equal(refusal.Message, await ReadMessageAsync(context));
        }

        [Fact]
        public async Task InvokeAsync_WhenTheAccountIsGone_Answers401WithABearerChallenge()
        {
            HttpContext context = await AnswerAsync(AuthenticatedUserException.AccountGone());

            Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
            Assert.StartsWith("Bearer", context.Response.Headers.WWWAuthenticate.ToString());
        }

        [Fact]
        public async Task InvokeAsync_WhenTheCurrentPasswordIsWrong_Answers401WithoutAChallenge()
        {
            HttpContext context = await AnswerAsync(new WrongCurrentPasswordException());

            Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
            Assert.False(context.Response.Headers.ContainsKey("WWW-Authenticate"));
        }

        [Fact]
        public async Task InvokeAsync_WhenAPasskeySignsNoOneIn_Answers401WithoutAChallenge()
        {
            HttpContext context = await AnswerAsync(new PasskeySignInRefusedException());

            Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
            Assert.False(context.Response.Headers.ContainsKey("WWW-Authenticate"));
        }

        [Fact]
        public async Task InvokeAsync_WhenByteShelfIsUnavailable_Answers502WithAMessage()
        {
            HttpContext context = await AnswerAsync(new ByteShelfUnavailableException("ByteShelf could not be reached while storing the photo.", new HttpRequestException()));

            Assert.Equal(StatusCodes.Status502BadGateway, context.Response.StatusCode);
            Assert.Equal("The photo store did not answer. Please try again later.", await ReadMessageAsync(context));
        }

        [Theory]
        [InlineData(StatusCodes.Status400BadRequest)]
        [InlineData(StatusCodes.Status408RequestTimeout)]
        [InlineData(StatusCodes.Status413PayloadTooLarge)]
        public async Task InvokeAsync_WhenARequestBodyIsRefused_AnswersTheRefusalsStatusWithItsMessage(int statusCode)
        {
            HttpContext context = await AnswerAsync(new BadHttpRequestException("Request body too large.", statusCode));

            Assert.Equal(statusCode, context.Response.StatusCode);
            Assert.Equal("Request body too large.", await ReadMessageAsync(context));
        }

        [Fact]
        public async Task InvokeAsync_WhenTheCallerWentAway_AnswersNothing()
        {
            // Arrange
            using CancellationTokenSource aborted = new CancellationTokenSource();
            await aborted.CancelAsync();
            DefaultHttpContext context = new DefaultHttpContext { RequestAborted = aborted.Token };
            context.Response.Body = new MemoryStream();

            // Act
            await MiddlewareThrowing(new TaskCanceledException()).InvokeAsync(context);

            // Assert
            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.Equal(0, context.Response.Body.Length);
        }

        [Fact]
        public async Task InvokeAsync_WhenCancelledWhileTheCallerIsStillThere_Answers500()
        {
            HttpContext context = await AnswerAsync(new TaskCanceledException());

            Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_WhenTheResponseHasStarted_LetsTheExceptionThrough()
        {
            // Arrange
            DefaultHttpContext context = new DefaultHttpContext();
            context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());
            InvalidOperationException failure = new InvalidOperationException("The photo stream broke off.");

            // Act & Assert
            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => MiddlewareThrowing(failure).InvokeAsync(context));
            Assert.Same(failure, exception);
        }

        private static async Task<HttpContext> AnswerAsync(Exception exception)
        {
            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) }, "Bearer");
            DefaultHttpContext context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
            context.Response.Body = new MemoryStream();
            await MiddlewareThrowing(exception).InvokeAsync(context);
            return context;
        }

        private static ExceptionHandlingMiddleware MiddlewareThrowing(Exception exception)
        {
            return new ExceptionHandlingMiddleware(_ => throw exception, NullLogger<ExceptionHandlingMiddleware>.Instance);
        }

        private static async Task<string?> ReadMessageAsync(HttpContext context)
        {
            context.Response.Body.Position = 0;
            using (JsonDocument body = await JsonDocument.ParseAsync(context.Response.Body))
            {
                return body.RootElement.GetProperty("message").GetString();
            }
        }

        /// <summary>
        /// A response whose headers have gone out, as a streamed photo's have.
        /// </summary>
        private sealed class StartedResponseFeature : HttpResponseFeature
        {
            public override bool HasStarted => true;
        }
    }
}
