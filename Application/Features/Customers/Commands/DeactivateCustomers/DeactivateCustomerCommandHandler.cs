using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.DeactivateCustomers
{
    public class DeactivateCustomerCommandHandler : IRequestHandler<DeactivateCustomerCommand, bool>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;

        public DeactivateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<bool> Handle(DeactivateCustomerCommand request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetByIdAsync(request.CustomerId);
            if (customer == null) 
                throw new NotFoundException(nameof(Customer), request.CustomerId);

            if (!customer.IsActive) return true;


            if (customer.CurrentBalanceYer != 0 || customer.CurrentBalanceSar != 0)
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new("Balance", "لا يمكن إيقاف هذا العميل لأن حسابه غير مصفر. يجب تسوية ديونه أو مستحقاته أولاً.")
                });
            }

            customer.IsActive = false;
            customer.DeactivatedByUserId = _user.UserId;
            customer.DeactivatedDate = DateTime.UtcNow;

            customer.LastModified = DateTime.UtcNow;
            customer.UserModified = _user.UserId;

            await _repo.UpdateAsync(customer);
            await _repo.SaveChangesAsync();

            return true;
        }
    }
}
