using Application.Common.Models;
using Application.DTOs.Categories;
using MediatR;

namespace Application.Features.Categories.Queries.GetCategoryById;

public sealed record GetCategoryByIdQuery(int Id) : IRequest<Result<CategoryDetailsDto>>;