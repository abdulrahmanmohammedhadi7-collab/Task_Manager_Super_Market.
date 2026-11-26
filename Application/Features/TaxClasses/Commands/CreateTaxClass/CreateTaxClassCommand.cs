using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClassws.Commands.CreateTaxClass
{

    public sealed record CreateTaxClassCommand(
        string ClassName,
        string CalculationType,
        decimal DefaultRate,
        string? Description = null
    ) : IRequest<Result<int>>;
}
