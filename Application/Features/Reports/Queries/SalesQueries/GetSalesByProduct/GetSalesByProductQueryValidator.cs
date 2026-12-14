using FluentValidation;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByProduct
{
    public sealed class GetSalesByProductQueryValidator : AbstractValidator<GetSalesByProductQuery>
    {
        public GetSalesByProductQueryValidator()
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

            RuleFor(x => x.PageNumber).GreaterThan(0).WithMessage("رقم الصفحة يجب أن يكون أكبر من صفر.");
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("حجم الصفحة يجب أن يكون بين 1 و 100.");
        }
    }
}
