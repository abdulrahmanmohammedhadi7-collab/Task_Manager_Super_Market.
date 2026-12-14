using Application.Interfaces.Persistence;
using FluentValidation;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
    {
        private readonly ICategoryRepository _categoryRepository;

        public UpdateCategoryValidator(ICategoryRepository categoryRepository)
        {
            _categoryRepository = categoryRepository;


            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(v => v.CategoryId)
                .GreaterThan(0).WithMessage("رقم القسم يجب ان يكون صالح.");

            RuleFor(v => v.Name)
                .NotEmpty().WithMessage("اسم القسم مطلوب.")
                .Must(name => name.Trim().Length >= 3). WithMessage("اسم القسم يجب أن يكون 3 أحرف على الأقل.")
                .MaximumLength(100).WithMessage("اسم القسم يجب ألا يتعدال 100 حرف")
                .Must(name => !name.Contains("  ")).WithMessage(" اسم القسم لايجب يحتوي على مسافات مزدوج");


            RuleFor(x => x.ParentCategoryId)
                 .GreaterThan(0).WithMessage("رقم القسم الأب يجب أن يكون رقماً صحيحاً أكبر من الصفر.")
                 .When(x => x.ParentCategoryId.HasValue);


            RuleFor(x => x)
            .Must(x => x.CategoryId != x.ParentCategoryId)
            .WithMessage("لا يمكن للقسم أن يكون أباً لنفسه!");

            RuleFor(x => x)
             .MustAsync(async (command, ct) =>
             {
                 return !await _categoryRepository.AnyAsync(c =>
                     c.Name == command.Name.Trim() &&
                     c.ParentCategoryId == command.ParentCategoryId &&
                     c.CategoryId != command.CategoryId);
             })
             .WithMessage(x => $"اسم القسم '{x.Name}' مستخدم مسبقاً في هذا المستوى.")
             .When(x => !string.IsNullOrWhiteSpace(x.Name));
        }
    }
 }   
