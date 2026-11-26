

using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Locations.Commands.UpdateLocation
{
    public class UpdateLocationValidator : AbstractValidator<UpdateLocationCommand>
    {
        private readonly IGenericRepository<Location> _locationRepo;

        public UpdateLocationValidator(IGenericRepository<Location> locationRepo)
        {
            _locationRepo = locationRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.LocationId)
                .GreaterThan(0)
                .WithMessage("رقم الموقع غير صالح.");

            RuleFor(x => x.LocationType)
                .NotEmpty().WithMessage("نوع الموقع مطلوب.")
                .Must(type => !string.IsNullOrWhiteSpace(type) &&
                              (type.Trim().ToUpperInvariant() == LocationTypes.Branch ||
                               type.Trim().ToUpperInvariant() == LocationTypes.Warehouse))
                .WithMessage($"نوع الموقع غير صالح. القيم المسموحة هي: {LocationTypes.Branch} (فرع بيع) أو {LocationTypes.Warehouse} (مخزن).");

            RuleFor(x => x.LocationName)
                .NotEmpty().WithMessage("اسم الموقع مطلوب.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= 3)
                .WithMessage("اسم الموقع يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 100)
                .WithMessage("اسم الموقع يجب ألا يتجاوز 100 حرف.")
                .Must(name => name != null && !name.Contains("  "))
                .WithMessage("اسم الموقع لا يجب أن يحتوي على مسافات مزدوجة متتالية.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _locationRepo.AnyAsync(
                    l => l.LocationId != cmd.LocationId && l.LocationName == cmd.LocationName.Trim()))
                .WithMessage("اسم الموقع مسجل لموقع آخر مسبقاً.")
                .When(x => x.LocationId > 0 && !string.IsNullOrWhiteSpace(x.LocationName));
        }
    }
}
