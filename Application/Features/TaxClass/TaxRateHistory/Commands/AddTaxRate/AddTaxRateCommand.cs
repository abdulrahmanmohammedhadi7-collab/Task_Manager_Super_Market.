using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Commands.AddTaxRate
{
    public sealed record AddTaxRateCommand(int TaxClassId, decimal RatePercentage) : IRequest<Result<int>>;
}
