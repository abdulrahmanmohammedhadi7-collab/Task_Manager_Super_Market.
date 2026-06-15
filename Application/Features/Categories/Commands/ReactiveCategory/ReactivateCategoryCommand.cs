using Application.DTOs;
using MediatR;


namespace Application.Features.Categories.Commands.ReactiveCategory
{
    public record ReactivateCategoryCommand(int CategoryId) : IRequest<ActionResponse>;
}
