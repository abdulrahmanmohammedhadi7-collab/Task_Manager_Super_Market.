using FluentValidation;
using FluentValidation.Results;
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
                var errors = new List<ValidationFailure>();

                // ✅ تنفيذ متسلسل وآمن مع EF Core DbContext (يمنع خطأ التوازي عند وجود أكثر من Validator يستخدم قاعدة البيانات)
                foreach (var validator in _validators)
                {
                    var validationResult = await validator.ValidateAsync(context, cancellationToken);
                    if (validationResult.Errors.Count > 0)
                    {
                        errors.AddRange(validationResult.Errors.Where(f => f != null));
                    }
                }

                if (errors.Count > 0)
                {
                    // نرمي خطأ FluentValidation الأصلي ليلتقطه Global Exception Middleware كـ 400 Bad Request
                    throw new ValidationException(errors);
                }
            }

            return await next();
        }
    }
}