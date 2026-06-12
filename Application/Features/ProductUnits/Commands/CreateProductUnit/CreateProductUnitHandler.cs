using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Commands.CreateProductUnit
{
    public class CreateProductUnitHandler : IRequestHandler<CreateProductUnitCommand, int>
    {
        private readonly IProductUnitRepository _ProductUnitrepo;
        private readonly IProductRepository _Productrepo;
        private readonly ICurrentUserService _user;
        private readonly ICurrencyRepository _currencyRepository;

        public CreateProductUnitHandler(IProductUnitRepository repo, IProductRepository productRepository, ICurrencyRepository currencyRepository , ICurrentUserService user)
        {
            _ProductUnitrepo = repo;
            _user = user;
            _Productrepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<int> Handle(CreateProductUnitCommand request, CancellationToken cancellationToken)
        {
            //(هل المنتج والعملة فعالين؟)
            if (!await _Productrepo.AnyAsync(c => c.ProductId == request.ProductId && c.IsActive))
                throw new BadRequestException("المنتج غير موجود أو موقوف.");

            if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                throw new BadRequestException("العملة غير موجودة أو موقوفة.");

            var adminId = _user.UserId;


            var unit = new ProductUnit
            {
                ProductId = request.ProductId,
                UnitName = request.UnitName.Trim(),
                Barcode = request.Barcode.Trim(),
                PiecesPerUnit = request.PiecesPerUnit,
                CurrencyId = request.CurrencyId,
                SalePrice = request.SalePrice,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _ProductUnitrepo.AddAsync(unit);
            await _ProductUnitrepo.SaveChangesAsync(); 

            return unit.UnitId;
        }
    }
}
