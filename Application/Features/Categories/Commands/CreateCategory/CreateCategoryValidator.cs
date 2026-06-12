
using FluentValidation;
using Application.Interfaces;

namespace Application.Features.Categories.Commands.CreateCategory;

public class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    private readonly ICategoryRepository _categoryRepository;

    public CreateCategoryValidator(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("اسم القسم مطلوب.")
            .MinimumLength(3).WithMessage("اسم القسم يجب أن يكون 3 أحرف على الأقل.")
            .Must(name => !name.StartsWith(" ") && !name.Contains("  "))
            .WithMessage("اسم القسم يجب ألا يبدأ بمسافة أو يحتوي على مسافات مزدوجة.");


        //  (ParentCategoryID)
        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).WithMessage("رقم القسم الأب يجب أن يكون رقماً صحيحاً أكبر من الصفر.")
            .When(x => x.ParentCategoryId.HasValue);


        RuleFor(x => x)
             .MustAsync(async (command, ct) =>
                 await _categoryRepository.IsNameUniqueAsync(command.Name.Trim(), command.ParentCategoryId))
             .WithMessage(x => $"اسم القسم '{x.Name}' موجود مسبقاً في هذا المستوى.");
    }

    
}
