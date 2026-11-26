

using Application.Common.Models;
using MediatR;

namespace Application.Features.Registers.Commands.DeactivateRegister
{
    public sealed record DeactivateRegisterCommand(int RegisterId) : IRequest<Result<bool>>;
}
