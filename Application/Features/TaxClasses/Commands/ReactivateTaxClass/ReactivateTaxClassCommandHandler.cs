using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.TaxClass.Commands.ReactivateTaxClass
{
    public class ReactivateTaxClassCommandHandler : IRequestHandler<ReactivateTaxClassCommand, Result<bool>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxClass> _TaxClassRepo;
        protected readonly ICurrentUserService _currentUser;
        private readonly ITaxCacheService _taxCache;
        private readonly IDateTimeProvider _dateTime;



        public ReactivateTaxClassCommandHandler(
            IGenericRepository<Domain.Entities.TaxClass> taxClassRepo,
            ICurrentUserService currentUser,ITaxCacheService taxCache,IDateTimeProvider dateTime )
        {
            _TaxClassRepo = taxClassRepo;
            _currentUser = currentUser;
            _taxCache = taxCache;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateTaxClassCommand request, CancellationToken cancellationToken)
        {

            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var taxClass = await _TaxClassRepo.GetByIdAsync(request.TaxClassId);

            if (taxClass == null)
                return Result<bool>.Failure("فئة الضريبه غير موجودة", 404);

            if (taxClass.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "فئة الضريبه مفعلة مسبقا");


            taxClass.IsActive = true;
            taxClass.DeactivatedByUserId = null;
            taxClass.DeactivatedDate = null;
            taxClass.LastModified = _dateTime.Now;
            taxClass.UserModified = adminId;


            await _TaxClassRepo.SaveChangesAsync();
            _taxCache.ClearCache();

            return Result<bool>.Success(true);

        }
    }
}
