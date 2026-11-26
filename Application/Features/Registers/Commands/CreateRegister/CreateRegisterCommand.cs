using Application.Common.Models;
using MediatR;

namespace Application.Features.Registers.Commands.CreateRegister
{
    public sealed record CreateRegisterCommand(string RegisterName,int LocationId) : IRequest<Result<int>>;
}
