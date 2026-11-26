

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.TaxClass.Commands.DeactivateTaxClass
{
    public class DeactivateTaxClassCommandHandler : IRequestHandler<DeactivateTaxClassCommand, Result<bool>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxClass> _TaxclassRepo;
        protected readonly ICurrentUserService _currentUser;
        protected readonly IProductRepository _productRepo;
        private readonly ITaxCacheService _taxCache;
        private readonly IDateTimeProvider _dateTime;



        public DeactivateTaxClassCommandHandler(IGenericRepository<Domain.Entities.TaxClass> taxclassRepo, IProductRepository product , ICurrentUserService currentUser,ITaxCacheService taxCache, IDateTimeProvider dateTime)
        {
            _TaxclassRepo = taxclassRepo;
            _currentUser = currentUser;
            _productRepo = product;
            _taxCache = taxCache;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivateTaxClassCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var taxClass = await _TaxclassRepo.GetByIdAsync(request.TaxClassId);
            DateTime now = _dateTime.Now;

            if (taxClass == null)
                return Result<bool>.Failure("فئة الضريبه غير موجودةى", 404);

            if (!taxClass.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "فئة الضريبه معطله مسبقا");

            if (taxClass.IsSystem)
                return Result<bool>.Failure("لا يمكن تعطيل فئة ضريبية أساسية محمية في النظام.", 400);

            bool isusedByActiveProduct = await _productRepo.AnyAsync(u => u.TaxClassId == request.TaxClassId && u.IsActive == true);

            if (isusedByActiveProduct) 
            {
                return Result<bool>.Failure("لا يمكن تعطيل فئة الضريبه لوجود منتجات نشطة مسعره بها . قم بتغيير ضريبة المنتجات اولا");

            }

            taxClass.IsActive = false;
            taxClass.DeactivatedByUserId = adminId;
            taxClass.DeactivatedDate = now;
            taxClass.LastModified = now;
            taxClass.UserModified = adminId;

            await _TaxclassRepo.SaveChangesAsync();

            _taxCache.ClearCache();

            return Result<bool>.Success(true);


        }
    }
}
