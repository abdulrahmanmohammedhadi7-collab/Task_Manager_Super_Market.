using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Orders.Commands.CancelOrder
{
    public class CancelOrderValidator : AbstractValidator<CancelOrderCommand>
    {
        private readonly IGenericRepository<Order> _orderRepo;

        public CancelOrderValidator(IGenericRepository<Order> orderRepo)
        {
            _orderRepo = orderRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.OrderId)
                .GreaterThan(0).WithMessage("رقم فاتورة المبيعات غير صالح.")
                .MustAsync(async (id, ct) => await _orderRepo.AnyAsync(o => o.OrderId == id))
                .WithMessage("فاتورة المبيعات المطلوبة غير موجودة.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("سبب الإلغاء يجب ألا يتجاوز 500 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Reason));
        }
    }
}
