using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Queries.GetActiveProductsByCategory
{
    public sealed record GetActiveProductsByCategoryQuery(int CategoryId) : IRequest<IReadOnlyList<ProductDto>>;

}
