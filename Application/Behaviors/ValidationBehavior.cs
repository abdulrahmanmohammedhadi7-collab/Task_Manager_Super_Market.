using FluentValidation;
using MediatR;

namespace Application.Behaviors 
{
    public class ValidationBehavior<TRequest, TResponse>
        : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
    {
        private readonly IEnumerable<IValidator<TRequest>> _validators;

        public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
        {
            _validators = validators;
        }

        public async Task<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            if (_validators.Any())
            {
                var context = new ValidationContext<TRequest>(request);

                // 🟢 استخدام ValidateAsync بدلاً من Validate العادية لأداء أفضل بكثير
                var validationResults = await Task.WhenAll(
                    _validators.Select(v => v.ValidateAsync(context, cancellationToken)));

                var errors = validationResults
                    .SelectMany(r => r.Errors)
                    .Where(f => f != null)
                    .ToList();

                if (errors.Any())
                {
                    // 🟢 هنا نرمي خطأ FluentValidation الأصلي، وصائد الأخطاء سيلتقطه كـ 400 Bad Request
                    throw new ValidationException(errors);
                }
            }

            return await next();
        }
    }
}