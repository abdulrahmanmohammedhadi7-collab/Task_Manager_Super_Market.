using MediatR;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public sealed record UpdateCategoryCommand(
        int CategoryId,         
        string Name,          
        int? ParentCategoryId

                 
    ) : IRequest<bool>;
} 