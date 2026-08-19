

using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.ReactivateTaxClass
{
    public sealed record class ReactivateTaxClassCommand(int TaxClassId) : IRequest<Result<bool>>;
   
}
