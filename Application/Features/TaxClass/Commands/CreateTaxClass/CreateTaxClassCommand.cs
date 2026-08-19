using Application.Common.Models;
using MediatR;

namespace Application.Features.TaxClass.Commands.CreateTaxClass
{
  public sealed record CreateTaxClassCommand(string ClassName) : IRequest<Result<int>>;
}
