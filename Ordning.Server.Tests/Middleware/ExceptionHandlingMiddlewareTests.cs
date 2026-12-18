using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Ordning.Server.Auth;
using Ordning.Server.Middleware;
using Ordning.Server.Users.Exceptions;

namespace Ordning.Server.Tests.Middleware
{
    /// <summary>
    /// Unit tests for the statuses ExceptionHandlingMiddleware answers the account exceptions with, each Users
    /// refusal by its kind, and which of its 401s tell the browser its session is over.
    /// </summary>
    public class ExceptionHandlingMiddlewareTests
    {
        [Fact]
        public async Task InvokeAsync_WhenAValueIsRefused_Answers400WithItsMessage()
        {
            HttpContext context = await AnswerAsync(new InvalidUserInputException("A display name is required."));

            Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
            context.Response.Body.Position = 0;
            Assert.Equal("{\"message\":\"A display name is required.\"}", await new StreamReader(context.Response.Body).ReadToEndAsync());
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
        public async Task InvokeAsync_WhenTheAccountHasNoSuchPasskey_Answers404()
        {
            HttpContext context = await AnswerAsync(new PasskeyNotFoundException());

            Assert.Equal((int)HttpStatusCode.NotFound, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_WhenTheEmailIsTaken_Answers409()
        {
            HttpContext context = await AnswerAsync(new DuplicateEmailException("ada@example.com"));

            Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_WhenItWouldRemoveTheLastAdmin_Answers409()
        {
            HttpContext context = await AnswerAsync(new LastAdminException());

            Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
        }

        private static async Task<HttpContext> AnswerAsync(Exception exception)
        {
            ExceptionHandlingMiddleware middleware = new ExceptionHandlingMiddleware(
                _ => throw exception,
                NullLogger<ExceptionHandlingMiddleware>.Instance);

            ClaimsIdentity identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) }, "Bearer");
            DefaultHttpContext context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
            context.Response.Body = new MemoryStream();
            await middleware.InvokeAsync(context);
            return context;
        }
    }
}
