using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Commands.DeactivateCurrency
{

    public class DeactivateCurrencyHandler : IRequestHandler<DeactivateCurrencyCommand, ActionResponse>
    {
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<FinancialAccount> _accountRepo; // 🌟 حقن الـ Generic مباشرة
        private readonly IGenericRepository<ProductUnit> _unitRepo;         // 🌟 حقن الـ Generic مباشرة
        private readonly ICurrentUserService _currentUser;

        public DeactivateCurrencyHandler(
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<FinancialAccount> accountRepo,
            IGenericRepository<ProductUnit> unitRepo,
            ICurrentUserService currentUser)
        {
            _currencyRepo = currencyRepo;
            _accountRepo = accountRepo;
            _unitRepo = unitRepo;
            _currentUser = currentUser;
        }

        public async Task<ActionResponse> Handle(DeactivateCurrencyCommand request, CancellationToken cancellationToken)
        {
            var currency = await _currencyRepo.GetByIdAsync(request.CurrencyId);
            if (currency == null) throw new NotFoundException(nameof(Currency), request.CurrencyId);

            if (!currency.IsActive)
                return new ActionResponse { Success = true, WasAlreadyInRequestedState = true, Message = "العملة معطلة مسبقاً." };

            if (currency.IsBase)
                throw new BadRequestException("لا يمكن إيقاف العملة الأساسية للنظام.");

            bool hasActiveAccounts = await _accountRepo.AnyAsync(a => a.BaseCurrencyId == request.CurrencyId && a.IsActive);
            if (hasActiveAccounts)
                throw new BadRequestException("لا يمكن إيقاف العملة لارتباطها بحسابات مالية نشطة.");

            bool hasActiveProductUnits = await _unitRepo.AnyAsync(u => u.CurrencyId == request.CurrencyId && u.IsActive);
            if (hasActiveProductUnits)
                throw new BadRequestException("لا يمكن إيقاف العملة لوجود وحدات منتجات نشطة مسعرة بها.");

            int adminId = _currentUser.UserId;
            DateTime now = DateTime.UtcNow;

            currency.IsActive = false;
            currency.DeactivatedByUserId = adminId;
            currency.DeactivatedDate = now;
            currency.LastModified = now;
            currency.UserModified = adminId;

            await _currencyRepo.UpdateAsync(currency);
            await _currencyRepo.SaveChangesAsync();

            return new ActionResponse { Success = true, WasAlreadyInRequestedState = false, Message = "تم إيقاف العملة بنجاح." };
        }
    }
}