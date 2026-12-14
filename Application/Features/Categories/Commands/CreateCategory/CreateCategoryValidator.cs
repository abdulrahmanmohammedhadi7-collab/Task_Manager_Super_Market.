
using FluentValidation;
using Application.Interfaces.Persistence;

namespace Application.Features.Categories.Commands.CreateCategory;

public class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    private readonly ICategoryRepository _categoryRepository;

    public CreateCategoryValidator(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;


        CascadeMode = CascadeMode.StopOnFirstFailure;

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("اسم القسم مطلوب.")
            .Must(name => name.Trim().Length >= 3).WithMessage("اسم القسم يجب أن يكون 3 أحرف على الأقل.")
            .MaximumLength(100).WithMessage("الاسم يجب الا يتعدى 100 حرفا")
            .Must(name => !name.Contains("  "))
            .WithMessage("اسم القسم لا يجب أن يحتوي على مسافات مزدوجة متتالية.");


        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).WithMessage("رقم القسم الأب يجب أن يكون رقماً صحيحاً أكبر من الصفر.")
            .When(x => x.ParentCategoryId.HasValue);


        RuleFor(x => x)
            .MustAsync(async (command, ct) =>
            {
                return !await _categoryRepository.AnyAsync(c =>
                    c.Name == command.Name.Trim() &&
                    c.ParentCategoryId == command.ParentCategoryId);
            })
            .WithMessage(x => $"اسم القسم '{x.Name}' موجود مسبقاً في هذا المستوى.")
            .When(x => !string.IsNullOrWhiteSpace(x.Name));

    }
    
}
