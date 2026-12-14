using FluentValidation;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesSummary
{
    public sealed class GetSalesSummaryQueryValidator : AbstractValidator<GetSalesSummaryQuery>
    {
        public GetSalesSummaryQueryValidator()
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.FromDate)
                .NotEmpty().WithMessage("تاريخ البداية مطلوب.");

            RuleFor(x => x.ToDate)
                .NotEmpty().WithMessage("تاريخ النهاية مطلوب.")
                .GreaterThanOrEqualTo(x => x.FromDate.Date)
                .WithMessage("تاريخ النهاية يجب أن يكون أكبر من أو يساوي تاريخ البداية.");

            RuleFor(x => x)
                .Must(x => (x.ToDate.Date - x.FromDate.Date).TotalDays <= 731)
                .WithMessage("نطاق التقرير لا يمكن أن يتجاوز سنتين (731 يوماً).");

            RuleFor(x => x.GroupBy)
                .Must(g => string.IsNullOrWhiteSpace(g)
                        || g.Equals("Day", StringComparison.OrdinalIgnoreCase)
                        || g.Equals("Month", StringComparison.OrdinalIgnoreCase))
                .WithMessage("قيمة GroupBy يجب أن تكون Day أو Month.");

            RuleFor(x => x.LocationId)
                .GreaterThan(0).When(x => x.LocationId.HasValue)
                .WithMessage("رقم الفرع غير صالح.");

            RuleFor(x => x.CashierUserId)
                .GreaterThan(0).When(x => x.CashierUserId.HasValue)
                .WithMessage("رقم الكاشير غير صالح.");
        }
    }
}
