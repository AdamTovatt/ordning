using EasyReasy.Auth;
using Microsoft.AspNetCore.Http;
using Ordning.Server.Auth;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;
using Ordning.Server.Refusals;
using System.Net;
using System.Text.Json;

namespace Ordning.Server.Middleware
{
    /// <summary>
    /// Middleware that handles exceptions globally and converts them to appropriate HTTP responses.
    /// </summary>
    public class ExceptionHandlingMiddleware
    {
        private static readonly JsonSerializerOptions BodyJson = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ExceptionHandlingMiddleware"/> class.
        /// </summary>
        /// <param name="next">The next middleware in the pipeline.</param>
        /// <param name="logger">The logger.</param>
        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        /// <summary>
        /// Invokes the middleware.
        /// </summary>
        /// <param name="context">The HTTP context.</param>
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // The caller went away, as a browser does with the photos of a page it leaves; there is no one to answer.
            }
            catch (Exception ex) when (!context.Response.HasStarted)
            {
                // Once the response has started, as a photo's has while it streams, its status can no longer change: the
                // exception goes on to Kestrel, which logs it and cuts the response off.
                await HandleExceptionAsync(context, ex);
            }
        }

        /// <summary>
        /// Handles exceptions and converts them to appropriate HTTP responses.
        /// </summary>
        /// <param name="context">The HTTP context.</param>
        /// <param name="exception">The exception to handle.</param>
        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            HttpStatusCode statusCode;
            string message;

            switch (exception)
            {
                case AuthenticatedUserException authEx:
                    // The session's account is gone: no credential guess, so EasyReasy.Auth's sign-in delay
                    // neither counts it nor clears its count, and the bearer challenge tells the browser its
                    // session is over, as a refused token's 401 does.
                    context.RefuseAuthenticatedCaller();
                    context.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
                    statusCode = HttpStatusCode.Unauthorized;
                    message = authEx.Message;
                    _logger.LogInformation("Signed-in user refused: {Message}", authEx.Message);
                    break;

                case RefusalException refusal:
                    statusCode = StatusOf(refusal.Kind);
                    message = refusal.Message;
                    _logger.LogInformation("Refused ({Kind}): {Message}", refusal.Kind, refusal.Message);
                    break;

                // The next three answer what Locations refuses: its repository throws DatabaseConstraintViolationException
                // and its service ArgumentException and InvalidOperationException, as it predates RefusalException.
                // Moving Locations onto refusals, which would end these three, is a change of its own.
                case DatabaseConstraintViolationException dbEx:
                    statusCode = HttpStatusCode.BadRequest;
                    message = dbEx.Message;
                    _logger.LogWarning(exception, "Database constraint violation: {Message}", dbEx.Message);
                    break;

                case ArgumentException argEx:
                    statusCode = HttpStatusCode.BadRequest;
                    message = argEx.Message;
                    _logger.LogWarning(exception, "Invalid argument: {Message}", argEx.Message);
                    break;

                case InvalidOperationException opEx:
                    statusCode = HttpStatusCode.BadRequest;
                    message = opEx.Message;
                    _logger.LogWarning(exception, "Invalid operation: {Message}", opEx.Message);
                    break;

                case BadHttpRequestException badRequestEx:
                    // A body the server could not read in full: too large (413), too slow (408), cut off or malformed (400).
                    statusCode = (HttpStatusCode)badRequestEx.StatusCode;
                    message = badRequestEx.Message;
                    _logger.LogInformation("Request body refused ({StatusCode}): {Message}", badRequestEx.StatusCode, badRequestEx.Message);
                    break;

                case ByteShelfUnavailableException byteShelfEx:
                    statusCode = HttpStatusCode.BadGateway;
                    message = "The photo store did not answer. Please try again later.";
                    _logger.LogError(exception, "ByteShelf unavailable: {Message}", byteShelfEx.Message);
                    break;

                default:
                    statusCode = HttpStatusCode.InternalServerError;
                    message = "An error occurred while processing your request.";
                    _logger.LogError(exception, "Unhandled exception occurred");
                    break;
            }

            context.Response.StatusCode = (int)statusCode;
            context.Response.ContentType = "application/json";

            string json = JsonSerializer.Serialize(new { message }, BodyJson);
            await context.Response.WriteAsync(json);
        }

        private static HttpStatusCode StatusOf(RefusalKind kind)
        {
            return kind switch
            {
                RefusalKind.Invalid => HttpStatusCode.BadRequest,
                RefusalKind.NotFound => HttpStatusCode.NotFound,
                RefusalKind.Conflict => HttpStatusCode.Conflict,

                // A plain 401, which the sign-in delay counts as a guess; no challenge, so a signed-in browser
                // keeps its session.
                RefusalKind.WrongCredential => HttpStatusCode.Unauthorized,
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of refusal."),
            };
        }
    }
}
