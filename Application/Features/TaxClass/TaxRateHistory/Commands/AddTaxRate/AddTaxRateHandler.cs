

using Application.Common.Models;
using Application.Interfaces;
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

          if(!await _taxClassRepo.AnyAsync(t => t.TaxClassId == request.TaxClassId && t.IsActive == true))
              return Result<int>.Failure("الفئة الضريبية غير موجودة أو معطلة. لا يمكن إضافة نسبة لها." ,404);


            int adminId = _currentUser.UserId;
            DateTime now = DateTime.UtcNow;


            var activeRate = await _rateRepo.GetTrackedAsync(r => r.TaxClassId == request.TaxClassId && r.IsActive == true);

            // إذا كان هناك נسبة قديمة، نعطلها
            if (activeRate != null)
            {
                // פحص: هل المدير يحاول إضافة نفس הנسبة الموجودة أصلاً؟
                if (activeRate.RatePercentage == request.RatePercentage)
                {
                    return Result<int>.Failure($"النسبة {request.RatePercentage}% هي النسبة الفعالة حالياً بالفعل.", 400);
                }

                activeRate.IsActive = false;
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
