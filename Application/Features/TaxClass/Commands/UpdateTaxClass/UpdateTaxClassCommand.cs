

using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{
    public sealed record class UpdateTaxClassCommand(int TaxClassId,string ClassName, string CalculationType, decimal DefaultRate, string? Description) : IRequest<Result<bool>>;
    
}
