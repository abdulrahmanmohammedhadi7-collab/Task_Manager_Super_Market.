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

namespace Application.Features.Currencies.Commands.ReactivateCurrency
{

    public class ReactivateCurrencyHandler : IRequestHandler<ReactivateCurrencyCommand, ActionResponse>
    {
        private readonly ICurrencyRepository _repository;
        private readonly ICurrentUserService _currentUser;

        public ReactivateCurrencyHandler(ICurrencyRepository repository, ICurrentUserService currentUser)
        {
            _repository = repository;
            _currentUser = currentUser;
        }

        public async Task<ActionResponse> Handle(ReactivateCurrencyCommand request, CancellationToken cancellationToken)
        {
            var currency = await _repository.GetByIdAsync(request.CurrencyId);
            if (currency == null) throw new NotFoundException(nameof(Currency), request.CurrencyId);

            if (currency.IsActive == true)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "العملة مفعلة مسبقاً."
                };
            }

            currency.IsActive = true;
            currency.DeactivatedByUserId = null;
            currency.DeactivatedDate = null;

            currency.LastModified = DateTime.UtcNow;
            currency.UserModified = _currentUser.UserId;

            await _repository.UpdateAsync(currency);
            await _repository.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم إعادة تفعيل العملة بنجاح."
            };
        }
    }
}
