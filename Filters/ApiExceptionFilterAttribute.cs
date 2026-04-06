using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MvcProject.Filters
{
    public class ApiExceptionFilterAttribute : ExceptionFilterAttribute
    {
        private readonly ILogger<ApiExceptionFilterAttribute> _logger;

        public ApiExceptionFilterAttribute(ILogger<ApiExceptionFilterAttribute> logger)
        {
            _logger = logger;
        }

        public override void OnException(ExceptionContext context)
        {
            _logger.LogError(context.Exception, "An unhandled exception occurred in API: {Message}", context.Exception.Message);

            var errorResponse = new
            {
                success = false,
                message = "An unexpected error occurred while processing your request.",
                details = context.HttpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true 
                            ? context.Exception.ToString() 
                            : null
            };

            context.Result = new ObjectResult(errorResponse)
            {
                StatusCode = 500
            };

            context.ExceptionHandled = true;
        }
    }
}
