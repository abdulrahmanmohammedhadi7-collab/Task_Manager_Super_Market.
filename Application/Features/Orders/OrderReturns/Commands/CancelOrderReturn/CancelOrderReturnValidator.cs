using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn
{
    public class CancelOrderReturnValidator : AbstractValidator<CancelOrderReturnCommand>
    {
        private readonly IGenericRepository<OrderReturn> _returnRepo;

        public CancelOrderReturnValidator(IGenericRepository<OrderReturn> returnRepo)
        {
            _returnRepo = returnRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ReturnId)
                .GreaterThan(0).WithMessage("رقم مرتجع المبيعات غير صالح.")
                .MustAsync(async (id, ct) => await _returnRepo.AnyAsync(r => r.ReturnId == id))
                .WithMessage("إيصال مرتجع المبيعات المطلوب غير موجود.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}
