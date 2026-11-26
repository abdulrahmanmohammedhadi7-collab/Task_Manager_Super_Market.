using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;
using Application.DTOs.Orders;

public interface IPricingAndTaxService
{
    // الدالة تأخذ الأصناف القادمة من الكاشير، والخصم الإجمالي، وتعيد لنا سلة موثوقة ومحسوبة
    Task<Result<OrderCalculationResult>> CalculateTotalsAsync(
       List<EnrichedItemDto> promotedItems,
        Dictionary<int, decimal> activeExchangeRates);
}