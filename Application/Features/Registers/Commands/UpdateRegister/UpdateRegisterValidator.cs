using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Registers.Commands.UpdateRegister
{
    public class UpdateRegisterValidator : AbstractValidator<UpdateRegisterCommand>
    {
        private readonly IGenericRepository<Register> _registerRepo;

        public UpdateRegisterValidator(IGenericRepository<Register> registerRepo)
        {
            _registerRepo = registerRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.RegisterId)
                .GreaterThan(0)
                .WithMessage("رقم جهاز الكاشير غير صالح.");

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

            // فحص عدم تكرار الاسم داخل نفس الفرع (مع استثناء الجهاز الحالي نفسه)
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _registerRepo.AnyAsync(
                    r => r.RegisterId != cmd.RegisterId
                      && r.LocationId == cmd.LocationId
                      && r.RegisterName == cmd.RegisterName.Trim()))
                .WithMessage("اسم جهاز الكاشير مسجل لجهاز آخر في هذا الفرع.")
                .When(x => x.RegisterId > 0 && x.LocationId > 0 && !string.IsNullOrWhiteSpace(x.RegisterName));
        }
    }
}
