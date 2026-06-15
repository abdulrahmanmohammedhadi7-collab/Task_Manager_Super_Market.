using Application.DTOs;
using MediatR;


namespace Application.Features.Categories.Commands.DeactivateCategory
{
    public record DeactivateCategoryCommand(int CategoryId) : IRequest<ActionResponse>;
}
