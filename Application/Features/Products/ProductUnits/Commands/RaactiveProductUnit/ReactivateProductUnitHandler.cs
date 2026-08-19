using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit
{
    public class ReactivateProductUnitHandler : IRequestHandler<ReactivateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _ProductUnitRepo;
        private readonly IProductRepository _Productrepo;
        private readonly ICurrentUserService _user;
        private readonly IGenericRepository<Currency> _currencyRepository;

        public ReactivateProductUnitHandler(IGenericRepository<ProductUnit> repo, IProductRepository productRepository  , IGenericRepository<Currency> currencyRepository, ICurrentUserService user)
        { _ProductUnitRepo = repo;
            _user = user;
            _Productrepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<Result<bool>> Handle(ReactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _ProductUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                return Result<bool>.Failure("لا يمكن تفعيل وحدة المنتج لانها غير موجودة", 404);

            if (unit.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "وحدة المنتج مفعله مسبقا");

            //هل يوجد وحدة أخرى "نشطة" لنفس المنتج أخذت نفس الاسم أو الباركود؟
            bool isNameOrBarcodeStolen = await _ProductUnitRepo.AnyAsync(u => u.IsActive == true &&u.ProductId == unit.ProductId && (u.Barcode == unit.Barcode || u.UnitName == unit.UnitName)); 
  
            if (isNameOrBarcodeStolen)
            {
               return Result<bool>.Failure("لا يمكن إعادة تفعيل هذه الوحدة. يوجد وحدة نشطة أخرى تستخدم نفس الباركود أو نفس اسم الوحدة حالياً.");
            }


            if (!await _Productrepo.AnyAsync(c => c.ProductId == unit.ProductId && c.IsActive))
               return Result<bool>.Failure("لا يمكن تفعيل الوحدة لأن المنتج التابع لها مُعطل أو موقوف.");

            if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == unit.CurrencyId && c.IsActive))
               return Result<bool>.Failure("لا يمكن تفعيل وحدة المنتجات لأن العملة غير موجودة أو موقوفة.");

         

            unit.IsActive = true;
            unit.DeactivatedByUserId = null;
            unit.DeactivatedDate = null;
            unit.LastModified = DateTime.UtcNow;
            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _ProductUnitRepo.SaveChangesAsync();

            return Result<bool>.Success(true);

        }
    }
}
