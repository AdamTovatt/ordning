using Microsoft.AspNetCore.Mvc.Filters;

namespace Ordning.Server.Middleware
{
    /// <summary>
    /// Reads a form body before model binding does, so a form the server cannot read is refused with its own status by
    /// <see cref="ExceptionHandlingMiddleware"/>: 413 for one larger than Kestrel's request size limit, as nginx in front of
    /// the server answers one larger than its own. Model binding would answer every one of them 400. Model binding then
    /// uses the form already read.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ReadFormBeforeBindingAttribute : Attribute, IAsyncResourceFilter
    {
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
                catch (BadHttpRequestException)
                {
                    throw;
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException)
                {
                    // A body that ends early or breaks the multipart format, which model binding would refuse as the
                    // client's fault too.
                    throw new BadHttpRequestException(exception.Message, StatusCodes.Status400BadRequest, exception);
                }
            }

            await next();
        }
    }
}
