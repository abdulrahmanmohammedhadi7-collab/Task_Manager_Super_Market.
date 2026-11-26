using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Periods.Commands.ClosePeriod
{
    public class ClosePeriodValidator : AbstractValidator<ClosePeriodCommand>
    {
        private readonly IGenericRepository<Period> _periodRepo;

        public ClosePeriodValidator(IGenericRepository<Period> periodRepo)
        {
            _periodRepo = periodRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PeriodId)
                .GreaterThan(0)
                .WithMessage("رقم الوردية غير صالح.");

            RuleFor(x => x.ActualCashYER)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("المبلغ الفعلي المعدود في الدرج لا يمكن أن يكون سالباً.");

            RuleFor(x => x.ClosingNotes)
                .MaximumLength(1000)
                .WithMessage("ملاحظات الإغلاق يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.ClosingNotes));

            // التأكد أن الوردية موجودة وفعالة
            RuleFor(x => x.PeriodId)
                .MustAsync(async (periodId, ct) => await _periodRepo.AnyAsync(p => p.PeriodId == periodId && p.IsActive))
                .WithMessage("الوردية المطلوبة غير موجودة أو معطلة.")
                .When(x => x.PeriodId > 0);
        }
    }
}
