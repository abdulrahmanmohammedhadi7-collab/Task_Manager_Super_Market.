using Application.Common.Models;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Registers.Commands.UpdateRegister
{
    public sealed record UpdateRegisterCommand(int RegisterId,string RegisterName,int LocationId) : IRequest<Result<bool>>;
}
