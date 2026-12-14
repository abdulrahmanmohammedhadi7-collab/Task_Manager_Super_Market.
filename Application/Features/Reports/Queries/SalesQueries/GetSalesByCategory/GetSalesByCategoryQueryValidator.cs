using FluentValidation;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByCategory
{
    public sealed class GetSalesByCategoryQueryValidator : AbstractValidator<GetSalesByCategoryQuery>
    {
        public GetSalesByCategoryQueryValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.FromDate).NotEmpty().WithMessage("تاريخ البداية مطلوب.");
            RuleFor(x => x.ToDate)
                .NotEmpty().WithMessage("تاريخ النهاية مطلوب.")
                .GreaterThanOrEqualTo(x => x.FromDate.Date)
                .WithMessage("تاريخ النهاية يجب أن يكون أكبر من أو يساوي تاريخ البداية.");

            RuleFor(x => x)
                .Must(x => (x.ToDate.Date - x.FromDate.Date).TotalDays <= 731)
                .WithMessage("نطاق التقرير لا يمكن أن يتجاوز سنتين.");

            RuleFor(x => x.SortBy)
                .Must(s => string.IsNullOrWhiteSpace(s)
                        || s.Equals("Revenue", StringComparison.OrdinalIgnoreCase)
                        || s.Equals("Profit", StringComparison.OrdinalIgnoreCase)
                        || s.Equals("Quantity", StringComparison.OrdinalIgnoreCase))
                .WithMessage("قيمة SortBy يجب أن تكون Revenue أو Profit أو Quantity.");
        }
    }
}
