using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.CreateTaxClass
{
  public sealed record CreateTaxClassCommand(string ClassName, string CalculationType, decimal DefaultRate, string? Description) : IRequest<Result<int>>;
}
