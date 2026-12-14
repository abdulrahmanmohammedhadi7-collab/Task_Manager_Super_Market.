using Application.Common.Models;
using Application.Features.TaxClassws.Commands.CreateTaxClass;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.TaxClasses.Commands.CreateTaxClass
{
    public class CreateTaxClassCommandHandler : IRequestHandler<CreateTaxClassCommand, Result<int>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxRepo;
        private readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
        private readonly ITaxCacheService _taxCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CreateTaxClassCommandHandler(
            IGenericRepository<Domain.Entities.TaxClass> taxRepo,
            IGenericRepository<Domain.Entities.TaxRateHistory> rateRepo,
            ITaxCacheService taxCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _taxRepo = taxRepo;
            _rateRepo = rateRepo;
            _taxCache = taxCache;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(CreateTaxClassCommand request, CancellationToken cancellationToken)
        {
            int adminId = _user.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            DateTime now = _dateTime.Now;
            string calcType = request.CalculationType.Trim().ToUpperInvariant();

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var taxClass = new Domain.Entities.TaxClass
                {
                    ClassName = request.ClassName.Trim(),
                    CalculationType = calcType,
                    DefaultRate = request.DefaultRate,
                    Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _taxRepo.AddAsync(taxClass);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // فتح السجل الأول في TaxRateHistory مباشرة في نفس المعاملة
                await _rateRepo.AddAsync(new Domain.Entities.TaxRateHistory
                {
                    TaxClassId = taxClass.TaxClassId,
                    RatePercentage = request.DefaultRate,
                    EffectiveDate = now,
                    EndDate = null,
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                });

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                _taxCache.ClearCache();

                return Result<int>.Success(taxClass.TaxClassId, 201, "تم إنشاء الفئة الضريبية واعتماد نسبتها الحالية بنجاح.");
            }
            catch (Exception ex)
            {
                // محاولة إلغاء المعاملة عند حدوث أي استثناء
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // نتجنب أن يحجب خطأ Rollback الاستثناء الأصلي
                }

                // استخراج تفاصيل الخطأ
                string details = ex.InnerException?.Message ?? ex.Message;

                // إرجاع خطأ داخلي
                return Result<int>.Failure(
                    $"حدث خطأ داخلي أثناء إنشاء الفئة الضريبية: {details}",
                    500);
            }
        }
    }
}
