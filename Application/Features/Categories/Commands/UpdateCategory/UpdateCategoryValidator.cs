using Application.Interfaces;
using FluentValidation;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Categories.Commands.UpdateCategory
{
    public class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
    {
        private readonly ICategoryRepository _categoryRepository;

        public UpdateCategoryValidator(ICategoryRepository categoryRepository)
        {
            _categoryRepository = categoryRepository;

            RuleFor(v => v.CategoryId)
                .GreaterThan(0).WithMessage("رقم القسم يجب ان يكون صالح.");

            // 2. تطبيق قيد (CK_CategoryName_Clean)
            RuleFor(v => v.Name)
                .NotEmpty().WithMessage("اسم القسم مطلوب.")
                .MinimumLength(3).WithMessage("اسم القسم يجب أن يكون 3 أحرف على الأقل.")
                .MaximumLength(100).WithMessage("اسم القسم يجب ألا يتعدال 100 حرف")
                .Must(name => !name.StartsWith(" ")).WithMessage("اسم القسم يجب ألا يبدأ بمسافة .")
                .Must(name => !name.Contains("  ")).WithMessage(" اسم القسم لايجب يحتوي على مسافات مزدوج");

            // 3. تطبيق قيد (CHK_Category_NotOwnParent)
            RuleFor(x => x)
            .Must(x => x.CategoryId != x.ParentCategoryId)
            .WithMessage("لا يمكن للقسم أن يكون أباً لنفسه!");

            // 3. فحص التكرار مع استثناء القسم نفسه (لأنه قد لا يغير اسمه)
            RuleFor(x => x)
            .MustAsync(async (command, ct) =>
                await _categoryRepository.IsNameUniqueAsync(command.Name.Trim(), command.ParentCategoryId, command.CategoryId))
            .WithMessage(x => $"اسم القسم '{x.Name}' مستخدم مسبقاً في هذا المستوى.");
        }
    }
 }   
