using FluentValidation;


namespace Application.Features.Reports.Queries.OperationalQueries.GetExpiryAlerts
{
    public sealed class GetExpiryAlertsQueryValidator : AbstractValidator<GetExpiryAlertsQuery>
    {
        public GetExpiryAlertsQueryValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.DaysAhead).InclusiveBetween(0, 730).WithMessage("عدد الأيام يجب أن يكون بين 0 و 730.");
            RuleFor(x => x.LocationId).GreaterThan(0).When(x => x.LocationId.HasValue).WithMessage("رقم الفرع غير صالح.");
            RuleFor(x => x.PageNumber).GreaterThan(0).WithMessage("رقم الصفحة يجب أن يكون أكبر من صفر.");
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("حجم الصفحة يجب أن يكون بين 1 و 100.");
        }
    }

}
