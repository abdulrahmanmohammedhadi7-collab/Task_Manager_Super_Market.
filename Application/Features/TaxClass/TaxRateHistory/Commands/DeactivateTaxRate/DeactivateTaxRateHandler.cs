

using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Commands.DeactivateTaxRate
{

    public class DeactivateTaxRateHandler : IRequestHandler<DeactivateTaxRateCommand, Result<bool>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
        private readonly ICurrentUserService _currentUser;

        public DeactivateTaxRateHandler(IGenericRepository<Domain.Entities.TaxRateHistory> rateRepo, ICurrentUserService currentUser)
        {
            _rateRepo = rateRepo;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(DeactivateTaxRateCommand request, CancellationToken cancellationToken)
        {
            var taxRate = await _rateRepo.GetByIdAsync(request.TaxRateId);
            if (taxRate == null) 
                return Result<bool>.Failure("نسبة الضريبة غير موجودة.", 404);

            if (taxRate.IsActive == false)
                return Result<bool>.SuccessWithNote(true, true, "النسبة ملغاة مسبقاً.");

            // تعطيل النسبة الخاطئة
            int adminId = _currentUser.UserId;
            taxRate.IsActive = false;
            taxRate.DeactivatedByUserId = adminId;
            taxRate.DeactivatedDate = DateTime.UtcNow;
            taxRate.LastModified = DateTime.UtcNow;
            taxRate.UserModified = adminId;


            await _rateRepo.SaveChangesAsync();
            return Result<bool>.Success(true);
        }
    }
}
