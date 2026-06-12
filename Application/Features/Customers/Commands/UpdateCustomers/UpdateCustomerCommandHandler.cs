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

namespace Application.Features.Customers.Commands.UpdateCustomers
{
    public class UpdateCustomerCommandHandler : IRequestHandler<UpdateCustomerCommand, bool>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;

        public UpdateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<bool> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetByIdAsync(request.CustomerId);
            if (customer == null)
                throw new NotFoundException(nameof(Customer), request.CustomerId);

            if (!customer.IsActive)
            {
                throw new BadRequestException(
                    "لا يمكن تعديل العميل لأنه معطّل. قم بتفعيله أولاً."
                );
            }

            customer.Name = request.Name.Trim();
            customer.Phone = request.Phone.Trim();
            customer.CreditLimitYer = request.CreditLimitYER;
            customer.CreditLimitSar = request.CreditLimitSAR;

            customer.LastModified = DateTime.UtcNow;
            customer.UserModified = _user.UserId;

            await _repo.UpdateAsync(customer);
            await _repo.SaveChangesAsync(); 
            return true;
        }
    }
}
