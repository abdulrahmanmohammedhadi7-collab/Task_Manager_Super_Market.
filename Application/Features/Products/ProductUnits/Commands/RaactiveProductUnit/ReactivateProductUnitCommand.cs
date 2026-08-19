using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit
{
    public sealed record ReactivateProductUnitCommand(int UnitId) : IRequest<Result<bool>>;
}
