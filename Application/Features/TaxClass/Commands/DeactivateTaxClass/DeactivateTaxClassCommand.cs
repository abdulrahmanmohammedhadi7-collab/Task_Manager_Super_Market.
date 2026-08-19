using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.DeactivateTaxClass
{
    public sealed record class DeactivateTaxClassCommand(int TaxClassId) : IRequest<Result<bool>>;
  
}
