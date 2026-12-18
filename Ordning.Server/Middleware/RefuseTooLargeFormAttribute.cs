using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ordning.Server.Middleware
{
    /// <summary>
    /// Answers a form body larger than Kestrel's request size limit with 413 Payload Too Large, as nginx in front of the server
    /// answers one larger than its own limit. Without it, model binding catches Kestrel's refusal and answers 400.
    /// It reads the form before model binding does; model binding then uses the form already read.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RefuseTooLargeFormAttribute : Attribute, IAsyncResourceFilter
    {
        /// <summary>
        /// The message a too-large form is answered with.
        /// </summary>
        public const string Message = "The upload is larger than the server accepts.";

        /// <inheritdoc />
        public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
        {
            HttpRequest request = context.HttpContext.Request;
            if (request.HasFormContentType)
            {
                try
                {
                    await request.ReadFormAsync(context.HttpContext.RequestAborted);
                }
                catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
                {
                    context.Result = new ObjectResult(new { message = Message }) { StatusCode = StatusCodes.Status413PayloadTooLarge };
                    return;
                }
            }

            await next();
        }
    }
}
