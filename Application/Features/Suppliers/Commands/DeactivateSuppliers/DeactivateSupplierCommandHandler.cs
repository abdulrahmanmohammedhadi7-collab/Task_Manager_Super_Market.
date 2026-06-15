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

namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public class DeactivateSupplierCommandHandler : IRequestHandler<DeactivateSupplierCommand, ActionResponse>
    {
        private readonly ISupplierRepository _repository;
        private readonly IProductRepository _productRepository;

        private readonly ICurrentUserService _currentUserService;

        public DeactivateSupplierCommandHandler(
            ISupplierRepository repository, IProductRepository productRepository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
            _productRepository = productRepository;
        }

        public async Task<ActionResponse> Handle(DeactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                throw new NotFoundException(nameof(Supplier), request.SupplierId);

            if (!supplier.IsActive)
            {

                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "المورد معطل مسبقاً."
                };
            }

            bool hasActiveProducts = await _productRepository.HasActiveProductsForSupplierAsync(request.SupplierId);
            if (hasActiveProducts)
                throw new BadRequestException("لا يمكن تعطيل المورد لارتباطه بمنتجات نشطة. قم بتعطيل المنتجات أو تغيير موردها أولاً.");

            if (supplier.CurrentBalanceYer != 0 || supplier.CurrentBalanceSar != 0)
                throw new BadRequestException("لا يمكن تعطيل هذا المورد لأن حسابه غير مُصَفَّر. يرجى تسوية الأرصدة أولاً.");

            supplier.IsActive = false;
            supplier.DeactivatedDate = DateTime.UtcNow;
            supplier.DeactivatedByUserId = _currentUserService.UserId;

            await _repository.UpdateAsync(supplier);
            await _repository.SaveChangesAsync();


            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = " تم تعطيل المورد بنجاح ."
            };
        }
    }
}
