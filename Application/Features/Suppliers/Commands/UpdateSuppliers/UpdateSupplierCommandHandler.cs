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

namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{

    public class UpdateSupplierCommandHandler : IRequestHandler<UpdateSupplierCommand, bool>
    {
        private readonly ISupplierRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public UpdateSupplierCommandHandler(
            ISupplierRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public async Task<bool> Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                throw new NotFoundException(nameof(Supplier), request.SupplierId);

            if (!supplier.IsActive)
            {
                throw new ValidationException(new[]
                {
                    new ValidationFailure(
                             "SupplierId",
                                         "لا يمكن تعديل مورد معطل. قم بتفعيله أولاً.")
                });
            }


            supplier.Name = request.Name;
            supplier.Phone = request.Phone;
            supplier.Notes = request.Notes;

            supplier.LastModified = DateTime.UtcNow;
            supplier.UserModified = _currentUserService.UserId;


            await _repository.UpdateAsync(supplier);
            await _repository.SaveChangesAsync(); 

            return true;
        }
    }
}
