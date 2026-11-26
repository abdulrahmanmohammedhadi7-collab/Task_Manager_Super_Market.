using Application.Common.Models;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Domain.Entities;

namespace Application.Interfaces.Services
{
    public interface IPurchasePaymentService
    {
        Task<Result<bool>> ProcessImmediatePaymentsAsync(
            PurchaseInvoice invoice,
            IReadOnlyList<CreatePurchasePaymentItemDto> payments,
            int? periodId,
            int currencyId,
            decimal exchangeRate,
            int userId,
            DateTime now);
    }
}
