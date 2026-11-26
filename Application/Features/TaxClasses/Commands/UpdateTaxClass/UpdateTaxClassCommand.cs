

using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{

    public sealed record UpdateTaxClassCommand(
        int TaxClassId,
        string ClassName,
        decimal NewRate,
        string? Description
    ) : IRequest<Result<bool>>;
}
