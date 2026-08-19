using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Commands.DeactivateTaxRate
{
    public record DeactivateTaxRateCommand(int TaxRateId) : IRequest<Result<bool>>;
}
