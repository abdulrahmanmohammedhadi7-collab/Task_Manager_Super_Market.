using Application.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Exceptions
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly IProblemDetailsService _problemDetailsService;
        private readonly IHostEnvironment _env;
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(
            IProblemDetailsService problemDetailsService,
            IHostEnvironment env,
            ILogger<GlobalExceptionHandler> logger)
        {
            _problemDetailsService = problemDetailsService;
            _env = env;
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            httpContext.Response.ContentType = "application/json";

            ProblemDetails problem;

            if (exception is ValidationException ex)
            {
                var groupedErrors = ex.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).ToArray()
                    );

                problem = new ProblemDetails
                {
                    Title = "خطأ في التحقق من البيانات",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = "One or more validation errors occurred",
                    Type = "https://httpstatuses.com/400"
                };

                problem.Extensions["errors"] = groupedErrors;
            }
            else if (exception is BadRequestException badRequestEx)
            {
                problem = new ProblemDetails
                {
                    Title = "طلب غير صحيح",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = badRequestEx.Message,
                    Type = "https://httpstatuses.com/400"
                };
            }
            else if (exception is NotFoundException notFoundEx)
            {
                problem = new ProblemDetails
                {
                    Title = "العنصر غير موجود",
                    Status = StatusCodes.Status404NotFound,
                    Detail = notFoundEx.Message,
                    Type = "https://httpstatuses.com/404"
                };
            }
            else if (exception is ForeignKeyViolationException fkException)
            {
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsJsonAsync(new
                {
                    Message = fkException.Message
                }, cancellationToken);

                return true;
            }
            else if (exception is UnauthorizedException unauthorizedEx)
            {
                problem = new ProblemDetails
                {
                    Title = "غير مصرح بالدخول",
                    Status = StatusCodes.Status401Unauthorized,
                    Detail = unauthorizedEx.Message,
                    Type = "https://httpstatuses.com/401"
                };
            }
            else if (exception is ConcurrencyConflictException concurrencyEx)
            {
                problem = new ProblemDetails
                {
                    Title = "تعارض تزامن",
                    Status = StatusCodes.Status409Conflict,
                    Detail = concurrencyEx.Message,
                    Type = "https://httpstatuses.com/409"
                };
            }
            else
            {
                var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Anonymous";
                _logger.LogError(
                    exception,
                    "Unhandled exception on {Method} {Path} | UserId={UserId} | TraceId={TraceId}",
                    httpContext.Request.Method,
                    httpContext.Request.Path,
                    userId,
                    httpContext.TraceIdentifier);

                problem = new ProblemDetails
                {
                    Title = "خطأ في الخادم",
                    Status = StatusCodes.Status500InternalServerError,
                    Detail = _env.IsDevelopment()
                        ? exception.Message
                        : "حدث خطأ غير متوقع في الخادم. يرجى مراجعة الدعم الفني.",
                    Type = "https://httpstatuses.com/500"
                };
                problem.Extensions["traceId"] = httpContext.TraceIdentifier;
            }

            httpContext.Response.StatusCode = problem.Status!.Value;

            await _problemDetailsService.WriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    ProblemDetails = problem
                });

            return true;
        }
    }
}