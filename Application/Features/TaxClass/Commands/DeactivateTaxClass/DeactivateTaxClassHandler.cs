

using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using MediatR;

namespace Application.Features.TaxClass.Commands.DeactivateTaxClass
{
    public class DeactivateTaxClassHandler : IRequestHandler<DeactivateTaxClassCommand, Result<bool>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxClass> _TaxclassRepo;
        protected readonly ICurrentUserService _currentUser;
        protected readonly IProductRepository _productRepo;


        public DeactivateTaxClassHandler(IGenericRepository<Domain.Entities.TaxClass> taxclassRepo, IProductRepository product , ICurrentUserService currentUser)
        {
            _TaxclassRepo = taxclassRepo;
            _currentUser = currentUser;
            _productRepo = product;
        }

        public async Task<Result<bool>> Handle(DeactivateTaxClassCommand request, CancellationToken cancellationToken)
        {
            var taxClass = await _TaxclassRepo.GetByIdAsync(request.TaxClassId);

            if (taxClass == null)
                return Result<bool>.Failure("فئة الضريبه غير موجودةى", 404);

            if (!taxClass.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "فئة الضريبه معطله مسبقا");

            bool isusedByActiveProduct = await _productRepo.AnyAsync(u => u.TaxClassId == request.TaxClassId && u.IsActive == true);

            if (isusedByActiveProduct) 
            {
                return Result<bool>.Failure("لا يمكن تعطيل فئة الضريبه لوجود منتجات نشطة مسعره بها . قم بتغيير ضريبة المنتجات اولا");

            }

            taxClass.IsActive = false;
            taxClass.DeactivatedByUserId = _currentUser.UserId;
            taxClass.DeactivatedDate = DateTime.UtcNow;
            taxClass.LastModified = DateTime.UtcNow;
            taxClass.UserModified = _currentUser.UserId;

            await _TaxclassRepo.SaveChangesAsync();

            return Result<bool>.Success(true);


        }
    }
}
