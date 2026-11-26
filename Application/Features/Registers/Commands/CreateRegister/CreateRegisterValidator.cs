

using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Registers.Commands.CreateRegister
{
    public class CreateRegisterValidator : AbstractValidator<CreateRegisterCommand>
    {
        private readonly IGenericRepository<Register> _registerRepo;

        public CreateRegisterValidator(IGenericRepository<Register> registerRepo)
        {
            _registerRepo = registerRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.LocationId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار فرع صالح.");

            RuleFor(x => x.RegisterName)
                .NotEmpty().WithMessage("اسم جهاز الكاشير مطلوب.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= 3)
                .WithMessage("اسم جهاز الكاشير يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 50)
                .WithMessage("اسم جهاز الكاشير يجب ألا يتجاوز 50 حرفاً.")
                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم جهاز الكاشير لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            // فحص عدم تكرار اسم الجهاز داخل نفس الفرع (LocationID + RegisterName)
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _registerRepo.AnyAsync(
                    r => r.LocationId == cmd.LocationId && r.RegisterName == cmd.RegisterName.Trim()))
                .WithMessage("اسم جهاز الكاشير مسجل مسبقاً في هذا الفرع.")
                .When(x => x.LocationId > 0 && !string.IsNullOrWhiteSpace(x.RegisterName));
        }
    }
}
