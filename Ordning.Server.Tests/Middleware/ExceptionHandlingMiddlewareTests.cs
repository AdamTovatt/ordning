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
    /// Unit tests for the statuses ExceptionHandlingMiddleware answers the account exceptions with, and which of
    /// its 401s tell the browser its session is over.
    /// </summary>
    public class ExceptionHandlingMiddlewareTests
    {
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
            Assert.Equal(0, context.Response.Headers.WWWAuthenticate.Count);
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
