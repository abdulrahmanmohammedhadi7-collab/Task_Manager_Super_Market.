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

namespace Application.Features.Suppliers.Commands.ReactivateSuppliers
{

    public class ReactivateSupplierCommandHandler : IRequestHandler<ReactivateSupplierCommand, ActionResponse>
    {
        private readonly ISupplierRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public ReactivateSupplierCommandHandler(
            ISupplierRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public async Task<ActionResponse> Handle(ReactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                throw new NotFoundException(nameof(Supplier), request.SupplierId);

            if (supplier.IsActive)
            {

                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "المورد مفعل مسبقاً."
                };
            }

            supplier.IsActive = true;

            supplier.LastModified = DateTime.UtcNow;
            supplier.UserModified = _currentUserService.UserId;

            supplier.DeactivatedByUserId = null;
            supplier.DeactivatedDate = null;

            await _repository.UpdateAsync(supplier);
            await _repository.SaveChangesAsync();



            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم اعادة تفعيل المورد بنجاح"
            };
        }
    }
}
