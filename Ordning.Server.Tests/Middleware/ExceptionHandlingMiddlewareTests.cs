using System.Net;
using System.Security.Claims;
using System.Text.Json;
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
        public static TheoryData<UserRefusalException, HttpStatusCode> Refusals { get; } = new TheoryData<UserRefusalException, HttpStatusCode>
        {
            { new InvalidUserInputException("A display name is required."), HttpStatusCode.BadRequest },
            { new UserNotFoundException(), HttpStatusCode.NotFound },
            { new PasskeyNotFoundException(), HttpStatusCode.NotFound },
            { new DuplicateEmailException("ada@example.com"), HttpStatusCode.Conflict },
            { new LastAdminException(), HttpStatusCode.Conflict },
        };

        [Theory]
        [MemberData(nameof(Refusals))]
        public async Task InvokeAsync_WhenTheServicesRefuse_AnswersTheStatusOfTheKindWithTheMessage(UserRefusalException refusal, HttpStatusCode expected)
        {
            HttpContext context = await AnswerAsync(refusal);

            Assert.Equal((int)expected, context.Response.StatusCode);
            context.Response.Body.Position = 0;
            using (JsonDocument body = await JsonDocument.ParseAsync(context.Response.Body))
            {
                Assert.Equal(refusal.Message, body.RootElement.GetProperty("message").GetString());
            }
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
