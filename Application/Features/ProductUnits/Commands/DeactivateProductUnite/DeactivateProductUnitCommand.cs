using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Commands.DeactivateProductUnite
{
    public record DeactivateProductUnitCommand(int UnitId) : IRequest<ActionResponse>;
}
