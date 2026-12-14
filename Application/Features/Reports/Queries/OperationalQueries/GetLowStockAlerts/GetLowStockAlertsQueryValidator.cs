using FluentValidation;


namespace Application.Features.Reports.Queries.OperationalQueries.GetLowStockAlerts
{

    public sealed class GetLowStockAlertsQueryValidator : AbstractValidator<GetLowStockAlertsQuery>
    {
        public GetLowStockAlertsQueryValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.LocationId).GreaterThan(0).When(x => x.LocationId.HasValue).WithMessage("رقم الفرع غير صالح.");
            RuleFor(x => x.CategoryId).GreaterThan(0).When(x => x.CategoryId.HasValue).WithMessage("رقم القسم غير صالح.");
            RuleFor(x => x.PageNumber).GreaterThan(0).WithMessage("رقم الصفحة يجب أن يكون أكبر من صفر.");
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("حجم الصفحة يجب أن يكون بين 1 و 100.");
        }
    }
}
