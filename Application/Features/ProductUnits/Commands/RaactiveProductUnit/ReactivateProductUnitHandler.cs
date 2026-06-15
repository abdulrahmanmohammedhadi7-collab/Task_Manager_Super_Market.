using Application.DTOs;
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

namespace Application.Features.ProductUnits.Commands.RaactiveProductUnit
{
    public class ReactivateProductUnitHandler : IRequestHandler<ReactivateProductUnitCommand, ActionResponse>
    {
        private readonly IProductUnitRepository _ProductUnitRepo;
        private readonly IProductRepository _Productrepo;
        private readonly ICurrentUserService _user;
        private readonly ICurrencyRepository _currencyRepository;

        public ReactivateProductUnitHandler(IProductUnitRepository repo, IProductRepository productRepository  , ICurrencyRepository currencyRepository, ICurrentUserService user)
        { _ProductUnitRepo = repo;
            _user = user;
            _Productrepo = productRepository;
            _currencyRepository = currencyRepository;
        }

        public async Task<ActionResponse> Handle(ReactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _ProductUnitRepo.GetByIdAsync(request.UnitId);

            if (unit == null)
                throw new NotFoundException(nameof(ProductUnit), request.UnitId);

            if (unit.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "وحدة المنتج مفعلة مسبقا."
                };

            }

            if (!await _Productrepo.AnyAsync(c => c.ProductId == unit.ProductId && c.IsActive))
                throw new BadRequestException("لا يمكن تفعيل الوحدة لأن المنتج التابع لها مُعطل أو موقوف.");

            if (!await _currencyRepository.AnyAsync(c => c.CurrencyId == unit.CurrencyId && c.IsActive))
                throw new BadRequestException("لا يمكن تفعيل وحدة المنتجات لأن العملة غير موجودة أو موقوفة.");

            unit.IsActive = true;
            unit.DeactivatedByUserId = null;
            unit.DeactivatedDate = null;
            unit.LastModified = DateTime.UtcNow;
            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _ProductUnitRepo.UpdateAsync(unit);
            await _ProductUnitRepo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم اعادة تفعيل وحدة المنتج."
            };

        }
    }
}
