using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Commands.DeactivateProducts
{
    public sealed record DeactivateProductCommand(int ProductId) : IRequest<ActionResponse>;
}
