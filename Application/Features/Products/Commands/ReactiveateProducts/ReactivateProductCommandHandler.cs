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

namespace Application.Features.Products.Commands.ReactiveateProducts
{
    public class ReactivateProductCommandHandler : IRequestHandler<ReactivateProductCommand, ReactivateProductResponse>
    {
        private readonly IProductRepository _productRepo;
        private readonly IProductUnitRepository _productUnitRepository; 
        private readonly ICategoryRepository _categoryRepo; 
        private readonly ICurrentUserService _currentUser;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ITaxClassRepository _taxClassRepository;

        public ReactivateProductCommandHandler(
            IProductRepository productRepo, IProductUnitRepository productUnitRepository,
            ICategoryRepository categoryRepo,
            ICurrentUserService currentUser,
            ISupplierRepository supplierRepo,
            ITaxClassRepository taxClassRepository)
        {
            _productRepo = productRepo;
            _categoryRepo = categoryRepo;
            _currentUser = currentUser;
            _supplierRepo = supplierRepo;
            _taxClassRepository = taxClassRepository;
            _productUnitRepository = productUnitRepository;
        }

        public async Task<ReactivateProductResponse> Handle(ReactivateProductCommand request, CancellationToken cancellationToken)
        {
            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                throw new NotFoundException(nameof(Product), request.ProductId);

            if (product.IsActive)
            {
                return new ReactivateProductResponse
                {
                    Success = true,
                    Message = "المنتج مفعل مسبقا",
                    HasWarning =false
                };
            }
            // 🌟 القاعدة المنطقية (Business Rule): هل القسم الخاص به مفعل؟
            bool isCategoryActive = await _categoryRepo.AnyAsync(c => c.CategoryId == product.CategoryId && c.IsActive);

            if (!isCategoryActive)
            {
                throw new BadRequestException(
                    "لا يمكن تفعيل المنتج لأن القسم التابع له مُعطل حالياً. قم بتفعيل القسم أولاً."
                );
            }


            bool isTaxClassActive = await _taxClassRepository.AnyAsync(t => t.TaxClassId == product.TaxClassId && t.IsActive);

            if (!isTaxClassActive)
            {
                throw new BadRequestException(
                    "لا يمكن تفعيل المنتج لأن فئة الضريبة المرتبطة به موقوفة. قم بتحديث الضريبة أولاً."
                );
            }

            bool hasSupplierWarning = false;
            if (product.SupplierId.HasValue)
            {
                bool isSupplierActive = await _supplierRepo.AnyAsync(s => s.SupplierId == product.SupplierId.Value && s.IsActive);
                if (!isSupplierActive)
                {
                    hasSupplierWarning = true; // نُسجل أن هناك مشكلة، لكن لا نوقف العملية!
                }
            }


            // إعادة التفعيل وتلبية قيد הדاتابيز بمسح بيانات التعطيل
            product.IsActive = true;
            product.DeactivatedByUserId = null;
            product.DeactivatedDate = null;

            product.LastModified = DateTime.UtcNow;
            product.UserModified = _currentUser.UserId;

            await _productRepo.UpdateAsync(product);

            var productUnits = await _productUnitRepository.GetUnitsByProductIdAndStatusToUpdateAsync(product.ProductId, false);

            foreach (var unit in productUnits)
            {
                if (!unit.IsActive)
                {
                    unit.IsActive = true;
                    unit.DeactivatedByUserId = null;
                    unit.DeactivatedDate = null;
                    unit.LastModified = DateTime.UtcNow;
                    unit.UserModified = _currentUser.UserId;

                    await _productUnitRepository.UpdateAsync(unit);
                }
            }

            await _productRepo.SaveChangesAsync();

            string finalMessage = hasSupplierWarning
        ? "تم תفعيل المنتج بنجاح. ⚠️ تنبيه: المورد المرتبط بهذا المنتج معطل! ستحتاج لتحديث بيانات المنتج قبل إصدار فواتير مشتريات جديدة."
        : "تم إعادة تفعيل المنتج بنجاح.";

            return new ReactivateProductResponse
            {
                Success = true,
                Message = finalMessage,
                HasWarning = hasSupplierWarning
            };
        }
    }
}
