

using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Commands.AddTaxRate
{

    public class AddTaxRateHandler : IRequestHandler<AddTaxRateCommand, Result<int>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxClassRepo;
        private readonly ICurrentUserService _currentUser;

        public AddTaxRateHandler(IGenericRepository< Domain.Entities.TaxRateHistory> rateRepo, IGenericRepository<Domain.Entities.TaxClass> taxClassRepo, ICurrentUserService currentUser)
        {
            _rateRepo = rateRepo;
            _currentUser = currentUser;
            _taxClassRepo = taxClassRepo;
        }

        public async Task<Result<int>> Handle(AddTaxRateCommand request, CancellationToken cancellationToken)
        {

            // جلب (فئة الضريبة) للتأكد من وجودها ونوعها
            var taxClass = await _taxClassRepo.GetByIdAsync(request.TaxClassId);

            if (taxClass == null)
                return Result<int>.Failure("فئة الضريبة غير موجودة.", 404);

            if (!taxClass.IsActive)
                return Result<int>.Failure("لا يمكن إضافة تسعيرة لفئة ضريبية معطلة. قم بتفعيلها أولاً.", 400);

            // 🌟 حماية محاسبية: التأكد أن النسبة المدخلة تتوافق مع "نوع" الفئة (نسبة أم ثابت أم معفي)
            if (taxClass.CalculationType == "EXEMPT" && request.RatePercentage != 0)
                return Result<int>.Failure("هذه الفئة معفاة (EXEMPT)، يجب أن يكون المقدار المدخل صفراً دائماً.", 400);

            if (taxClass.CalculationType == "PERCENTAGE" && (request.RatePercentage < 0 || request.RatePercentage > 100))
                return Result<int>.Failure("هذه الفئة (نسبة مئوية)، يجب أن يكون الرقم المُدخل بين 0 و 100.", 400);

            if (taxClass.CalculationType == "FIXED" && request.RatePercentage < 0)
                return Result<int>.Failure("هذه الفئة (مبلغ ثابت)، لا يمكن أن يكون المبلغ سالباً.", 400);


            int adminId = _currentUser.UserId;
            DateTime now = DateTime.UtcNow;


            var activeRate = await _rateRepo.GetTrackedAsync(r => r.TaxClassId == request.TaxClassId && r.IsActive == true && r.IsCurrent == true);

            // إذا كان هناك تسعيره قديمة، نعطلها
            if (activeRate != null)
            {
                if (activeRate.RatePercentage == request.RatePercentage)
                {
                    return Result<int>.Failure($"التسعيرة {request.RatePercentage}% هي الفعالة حالياً بالفعل.", 400);
                }


                // 🌟 عزل السعر القديم (لا نحذفه، بل ننهي صلاحيته רק)
                activeRate.IsCurrent = false;   // لم يعد הוא السعر اللحظي
                activeRate.EndDate = now;       // انتهى عمره בهذه الثانية
                activeRate.DeactivatedByUserId = adminId;
                activeRate.DeactivatedDate = now;
                activeRate.LastModified = now;
                activeRate.UserModified = adminId;

            }

            // 🌟 2. إنشاء النسبة החדيدة
            var newRate = new Domain.Entities.TaxRateHistory
            {
                TaxClassId = request.TaxClassId,
                RatePercentage = request.RatePercentage,
                EffectiveDate = now, // تبدأ من هذه اللحظة
                IsCurrent = true,
                IsActive = true,

                CreatedAt = now,
                CreatedBy = adminId,
                LastModified = now,
                UserModified = adminId
            };

            await _rateRepo.AddAsync(newRate);

            await _rateRepo.SaveChangesAsync();

            return Result<int>.Success(newRate.TaxRateId, 201);
        }
    }
}
