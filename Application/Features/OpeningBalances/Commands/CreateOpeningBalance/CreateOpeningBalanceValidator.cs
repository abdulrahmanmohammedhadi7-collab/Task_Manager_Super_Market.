using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.OpeningBalances.Commands.CreateOpeningBalance
{
    public class CreateOpeningBalanceValidator : AbstractValidator<CreateOpeningBalanceCommand>
    {
        public CreateOpeningBalanceValidator(IGenericRepository<OpeningBalance> genericRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("العملة مطلوبة.");
            RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).WithMessage("الرصيد يجب أن يكون موجباً.");

            RuleFor(x => x.CustomerId).GreaterThan(0).When(x => x.CustomerId.HasValue)
                .WithMessage("قم المعرف للعميل يجب ان يكون رقما صحيحااكبر من الصفر0"); 
            RuleFor(x => x.SupplierId).GreaterThan(0).When(x => x.SupplierId.HasValue)
                 .WithMessage("رقم المعرف للمورد يجب ان يكون رقما صحيحا اكبر من الصفر"); 

            // 🌟 1. تطبيق קيد הדاتابيز (CK_Opening_Target) - (XOR Logic)
            RuleFor(x => x)
                .Must(cmd => cmd.SupplierId.HasValue && !cmd.CustomerId.HasValue ||
                             cmd.CustomerId.HasValue && !cmd.SupplierId.HasValue)
                .WithMessage("يجب تحديد إما (مورد) أو (عميل). لا يمكن تحديدهما معاً، ولا تركهما فارغين.");

            // 🌟 2. تطبيق קيد الداتابيز للعملاء (CK_OpeningBalance_CustomerCurrency)
            RuleFor(x => x)
                .Must(cmd => !cmd.CustomerId.HasValue || cmd.CurrencyId == 1) // 1 = يمني
                .WithMessage("أرصدة العملاء الافتتاحية يجب أن تكون بالعملة المحلية (الريال اليمني) فقط.");

            // 🌟 3. فحص التفرد المفلتر (Unique Index)
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                {
                    // إذا كان مورداً
                    if (cmd.SupplierId.HasValue)
                        return !await genericRepo.AnyAsync(ob => ob.SupplierId == cmd.SupplierId && ob.CurrencyId == cmd.CurrencyId && ob.IsActive);

                    // إذا كان عميلاً
                    return !await genericRepo.AnyAsync(ob => ob.CustomerId == cmd.CustomerId && ob.CurrencyId == cmd.CurrencyId && ob.IsActive);
                })
                .WithMessage("يوجد رصيد افتتاحي نشط مسجل مسبقاً بهذا الاسم ونفس العملة.");
        }
    }
}
