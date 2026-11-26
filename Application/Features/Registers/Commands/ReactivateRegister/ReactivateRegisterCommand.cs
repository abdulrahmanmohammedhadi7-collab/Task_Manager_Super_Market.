

using Application.Common.Models;
using MediatR;

namespace Application.Features.Registers.Commands.ReactivateRegister
{
    public sealed record ReactivateRegisterCommand(int RegisterId) : IRequest<Result<bool>>;
}
