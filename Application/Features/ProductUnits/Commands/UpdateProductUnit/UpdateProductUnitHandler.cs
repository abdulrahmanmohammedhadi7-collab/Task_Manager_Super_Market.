using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;


namespace Application.Features.ProductUnits.Commands.UpdateProductUnit
{
    public class UpdateProductUnitHandler : IRequestHandler<UpdateProductUnitCommand, bool>
    {
        private readonly IProductUnitRepository _ProductUnitRepo;
        private readonly IProductRepository _ProductRepo;
        private readonly ICurrencyRepository _currencyRepository;
        private readonly ICurrentUserService _user;

        public UpdateProductUnitHandler(IProductUnitRepository repo, ICurrencyRepository currencyRepository, IProductRepository productRepository, ICurrentUserService user)
        {   _ProductUnitRepo = repo;
            _user = user;
            _ProductRepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<bool> Handle(UpdateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _ProductUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                throw new NotFoundException(nameof(ProductUnit), request.UnitId);

            if (!unit.IsActive)
                throw new BadRequestException("لا يمكن تعديل وحدة المنتج لأنها غير نشطة.");


            if (!await _ProductRepo.AnyAsync(c => c.ProductId == request.ProductId && c.IsActive))
                throw new NotFoundException("المنتج غير موجود أو موقوف.");

            if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                throw new NotFoundException("العملة غير موجودة أو موقوفة.");

            unit.UnitName = request.UnitName.Trim();
            unit.Barcode = request.Barcode.Trim();
            unit.PiecesPerUnit = request.PiecesPerUnit;
            unit.CurrencyId = request.CurrencyId;
            unit.SalePrice = request.SalePrice;

            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _ProductUnitRepo.UpdateAsync(unit);
            await _ProductUnitRepo.SaveChangesAsync(); // 👈 الحفظ الفعلي

            return true;
        }
    }
}
