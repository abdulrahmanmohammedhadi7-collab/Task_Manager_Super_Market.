using Application.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;


namespace API.Exceptions 
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly IProblemDetailsService _problemDetailsService;

        public GlobalExceptionHandler(IProblemDetailsService problemDetailsService)
        {
            _problemDetailsService = problemDetailsService;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            httpContext.Response.ContentType = "application/json";

            ProblemDetails problem;

            // 🟢 1) Validation Errors (FluentValidation)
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


            // 🌟 2. الشرط الجديد: اصطياد خطأ الـ Foreign Key המخصص الخاص بك
            else if (exception is ForeignKeyViolationException fkException)
            {
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsJsonAsync(new
                {
                    Message = fkException.Message // سيطبع: "فشلت العملية. السجل المرتبط غير موجود."
                }, cancellationToken);

                return true;
            }

            //UnauthorizedAccessException اصطياد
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

            // 🔴 3) All Other Unexpected Errors
            else
            {
                problem = new ProblemDetails
                {
                    Title = "خطأ في الخادم",
                    Status = StatusCodes.Status500InternalServerError,
                    Detail = exception.Message, // في الإنتاج الفعلي، يفضل تغييرها لرسالة عامة مثل "An unexpected error occurred"
                    Type = "https://httpstatuses.com/500"
                };
            }

            // 🟢 IMPORTANT: sync HTTP status with problem status
            httpContext.Response.StatusCode = problem.Status!.Value;

            // 🟢 write response using official ProblemDetails service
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