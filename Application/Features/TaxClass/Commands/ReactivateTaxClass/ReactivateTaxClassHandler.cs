
using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.Commands.ReactivateTaxClass
{
    public class ReactivateTaxClassHandler : IRequestHandler<ReactivateTaxClassCommand, Result<bool>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxClass> _TaxClassRepo;
        protected readonly ICurrentUserService _currentUser;


        public ReactivateTaxClassHandler(IGenericRepository<Domain.Entities.TaxClass> taxClassRepo, ICurrentUserService currentUser )
        {
            _TaxClassRepo = taxClassRepo;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(ReactivateTaxClassCommand request, CancellationToken cancellationToken)
        {
            var taxClass = await _TaxClassRepo.GetByIdAsync(request.TaxClassId);

            if (taxClass == null)
                return Result<bool>.Failure("فئة الضريبه غير موجودة", 404);

            if (taxClass.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "فئة الضريبه مفعلة مسبقا");


            taxClass.IsActive = true;
            taxClass.DeactivatedByUserId = null;
            taxClass.DeactivatedDate = null;
            taxClass.LastModified = DateTime.UtcNow;
            taxClass.UserModified = _currentUser.UserId;


            await _TaxClassRepo.SaveChangesAsync();
            return Result<bool>.Success(true);

        }
    }
}
