using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite
{
    public sealed record DeactivateProductUnitCommand(int UnitId) : IRequest<Result<bool>>;
}
