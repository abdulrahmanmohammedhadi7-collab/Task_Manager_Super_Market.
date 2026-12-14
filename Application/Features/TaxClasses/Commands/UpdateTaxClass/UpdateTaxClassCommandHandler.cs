using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using MediatR;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{
    public class UpdateTaxClassCommandHandler : IRequestHandler<UpdateTaxClassCommand, Result<bool>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxRepo;
        private readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
        private readonly ITaxCacheService _taxCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public UpdateTaxClassCommandHandler(
            IGenericRepository<Domain.Entities.TaxClass> taxRepo,
            IGenericRepository<Domain.Entities.TaxRateHistory> rateRepo,
            ITaxCacheService taxCache,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _taxRepo = taxRepo;
            _rateRepo = rateRepo;
            _taxCache = taxCache;
            _dateTime = dateTime;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(UpdateTaxClassCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var taxClass = await _taxRepo.GetByIdAsync(request.TaxClassId);
            if (taxClass == null)
                return Result<bool>.Failure("الفئة الضريبية المطلوبة غير موجودة.", 404);

            if (!taxClass.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل فئة ضريبية معطّلة. قم بتفعيلها أولاً.", 400);

            string cleanName = request.ClassName.Trim();

            // حماية الفئات الأساسية (IsSystem = 1) قبل الاصطدام بـ TRG_ProtectSystemTaxClasses
            if (taxClass.IsSystem && taxClass.ClassName != cleanName)
                return Result<bool>.Failure("لا يمكن تغيير اسم فئة ضريبية أساسية في النظام.", 400);

            // فحص اتساق النسبة مع نوع الحساب (CK_TaxClasses_RateLogic)
            if (taxClass.CalculationType == TaxCalculationTypes.Exempt && request.NewRate != 0m)
                return Result<bool>.Failure("الفئة المعفاة (EXEMPT) يجب أن تبقى نسبتها 0.", 400);

            if (taxClass.CalculationType == TaxCalculationTypes.Percentage && request.NewRate > 100m)
                return Result<bool>.Failure("النسبة المئوية للضريبة لا يمكن أن تتجاوز 100%.", 400);

            DateTime now = _dateTime.Now;
            bool rateChanged = taxClass.DefaultRate != request.NewRate;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 1. تحديث بيانات الفئة (لا نعيد تعيين ClassName إذا كانت IsSystem)
                if (!taxClass.IsSystem)
                    taxClass.ClassName = cleanName;

                taxClass.DefaultRate = request.NewRate;
                taxClass.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
                taxClass.LastModified = now;
                taxClass.UserModified = adminId;

                // 2. إذا تغيّرت النسبة، نغلق السجل الحالي في TaxRateHistory ونفتح سطراً جديداً دون تداخل زمني
                if (rateChanged)
                {
                    var currentRate = await _rateRepo.GetTrackedAsync(
                        r => r.TaxClassId == taxClass.TaxClassId && r.IsCurrent && r.IsActive);

                    // ✅ إصلاح: توحيد تاريخ الإغلاق وبداية السجل الجديد لمنع تداخل التواريخ
                    DateTime effectiveTime = currentRate != null && now < currentRate.EffectiveDate
                        ? currentRate.EffectiveDate
                        : now;

                    if (currentRate != null)
                    {
                        currentRate.IsCurrent = false;
                        currentRate.EndDate = effectiveTime;
                        currentRate.LastModified = now;
                        currentRate.UserModified = adminId;
                    }

                    await _rateRepo.AddAsync(new Domain.Entities.TaxRateHistory
                    {
                        TaxClassId = taxClass.TaxClassId,
                        RatePercentage = request.NewRate,
                        EffectiveDate = effectiveTime,
                        EndDate = null,
                        IsCurrent = true,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = adminId,
                        LastModified = now,
                        UserModified = adminId
                    });
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // 3. مسح كاش الضرائب فوراً لتعمل النسبة الجديدة في المبيعات مباشرة
                _taxCache.ClearCache();

                return Result<bool>.Success(true, 200, "تم تحديث الفئة الضريبية ونسبتها بنجاح.");
            }
            catch (Exception ex)
            {
                // ✅ إصلاح: حماية Rollback من إخفاء الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإرجاع الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء تحديث الفئة الضريبية: {ex.Message}", 500);
            }
        }
    }
}