using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;

namespace Application.Interfaces.Services
{
    public interface IPurchasePricingService
    {
        Task<Result<PurchaseCalculationResult>> CalculateTotalsAsync(
            IReadOnlyList<CreatePurchaseInvoiceItemDto> items,
            IReadOnlyList<CreatePurchasePaymentItemDto>? payments,
            decimal exchangeRate);
    }
}
