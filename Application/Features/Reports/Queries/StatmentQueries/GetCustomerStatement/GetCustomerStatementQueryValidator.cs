using FluentValidation;


namespace Application.Features.Reports.Queries.StatmentQueries.GetCustomerStatement
{
    public sealed class GetCustomerStatementQueryValidator : AbstractValidator<GetCustomerStatementQuery>
    {
        public GetCustomerStatementQueryValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.CustomerId).GreaterThan(0).WithMessage("رقم العميل غير صالح.");
            RuleFor(x => x.FromDate).NotEmpty().WithMessage("تاريخ البداية مطلوب.");
            RuleFor(x => x.ToDate)
                .NotEmpty().WithMessage("تاريخ النهاية مطلوب.")
                .GreaterThanOrEqualTo(x => x.FromDate.Date)
                .WithMessage("تاريخ النهاية يجب أن يكون أكبر من أو يساوي تاريخ البداية.");
            RuleFor(x => x)
                .Must(x => (x.ToDate.Date - x.FromDate.Date).TotalDays <= 731)
                .WithMessage("نطاق التقرير لا يمكن أن يتجاوز سنتين.");
        }
    }
}
