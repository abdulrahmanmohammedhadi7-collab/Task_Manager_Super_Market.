using FluentValidation;


namespace Application.Features.Reports.Queries.OperationalQueries.GetAuditVoidsAndReturns
{
    public sealed class GetAuditVoidsAndReturnsQueryValidator : AbstractValidator<GetAuditVoidsAndReturnsQuery>
    {
        private static readonly string[] AllowedCategories =
            { "All", "CancelledOrders", "OrderReturns", "CancelledCash", "CancelledBatches", "CancelledPurchases" };

        public GetAuditVoidsAndReturnsQueryValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.FromDate).NotEmpty().WithMessage("تاريخ البداية مطلوب.");
            RuleFor(x => x.ToDate)
                .NotEmpty().WithMessage("تاريخ النهاية مطلوب.")
                .GreaterThanOrEqualTo(x => x.FromDate.Date)
                .WithMessage("تاريخ النهاية يجب أن يكون أكبر من أو يساوي تاريخ البداية.");
            RuleFor(x => x).Must(x => (x.ToDate.Date - x.FromDate.Date).TotalDays <= 731).WithMessage("نطاق التقرير لا يمكن أن يتجاوز سنتين.");
            RuleFor(x => x.Category)
                .Must(c => string.IsNullOrWhiteSpace(c) || AllowedCategories.Contains(c, StringComparer.OrdinalIgnoreCase))
                .WithMessage("تصنيف الرقابة غير صالح.");
        }
    }
}
