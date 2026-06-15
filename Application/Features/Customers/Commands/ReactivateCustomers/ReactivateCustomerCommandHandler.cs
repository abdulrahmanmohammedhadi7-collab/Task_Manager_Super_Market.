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

namespace Application.Features.Customers.Commands.ReactivateCustomers
{
    public class ReactivateCustomerCommandHandler : IRequestHandler<ReactivateCustomerCommand, ActionResponse>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;

        public ReactivateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<ActionResponse> Handle(ReactivateCustomerCommand request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetByIdAsync(request.CustomerId);
            if (customer == null) throw new NotFoundException(nameof(Customer), request.CustomerId);

            if (customer.IsActive)
            {

                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "العميل مفعل مسبقا"
                };
            }

            customer.IsActive = true;
            customer.DeactivatedByUserId = null;
            customer.DeactivatedDate = null;
            customer.LastModified = DateTime.UtcNow;
            customer.UserModified = _user.UserId;

            await _repo.UpdateAsync(customer);
            await _repo.SaveChangesAsync();


            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم اعادة تفعيل العميل بنجاح"
            };
        }
    }
}
