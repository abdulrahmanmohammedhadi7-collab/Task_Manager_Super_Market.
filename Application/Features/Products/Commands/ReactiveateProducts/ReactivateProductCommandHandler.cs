using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;

using MediatR;


namespace Application.Features.Products.Commands.ReactiveateProducts
{
    public class ReactivateProductCommandHandler : IRequestHandler<ReactivateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<ProductUnit> _productUnitRepository; 
        private readonly ICategoryRepository _categoryRepo; 
        private readonly ICurrentUserService _currentUser;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ITaxClassRepository _taxClassRepository;

        public ReactivateProductCommandHandler(IProductRepository productRepo, IGenericRepository<ProductUnit> productUnitRepository,ICategoryRepository categoryRepo,ICurrentUserService currentUser,ISupplierRepository supplierRepo,ITaxClassRepository taxClassRepository)
        {
            _productRepo = productRepo;
            _categoryRepo = categoryRepo;
            _currentUser = currentUser;
            _supplierRepo = supplierRepo;
            _taxClassRepository = taxClassRepository;
            _productUnitRepository = productUnitRepository;
        }

        public async Task<Result<bool>> Handle(ReactivateProductCommand request, CancellationToken cancellationToken)
        {
            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لانه غير موجود", 404);

            if (product.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المنتج مفعل مسبقا");

            bool isCategoryActive = await _categoryRepo.AnyAsync(c => c.CategoryId == product.CategoryId && c.IsActive);

            if (!isCategoryActive)
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لأن القسم التابع له مُعطل حالياً. قم بتفعيل القسم أولاً.");
            


            bool isTaxClassActive = await _taxClassRepository.AnyAsync(t => t.TaxClassId == product.TaxClassId && t.IsActive);

            if (!isTaxClassActive)
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لأن فئة الضريبة المرتبطة به موقوفة. قم بتحديث الضريبة أولاً.");

            // هل يوجد منتج *آخر* نشط يمتلك نفس اسم هذا المنتج المعطل؟
            bool isNameStolen = await _productRepo.AnyAsync(p =>
                p.Name == product.Name &&
                p.IsActive == true &&
                p.ProductId != product.ProductId); // نستثني المنتج نفسه 

            if (isNameStolen)
            {
                // نرجع 400 Bad Request
                return Result<bool>.Failure($"لا يمكن إعادة تفعيل هذا المنتج. يوجد منتج آخر نشط يستخدم الاسم '{product.Name}' حالياً. الرجاء تغيير اسم أحدهما أولاً.");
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

            var productUnits = await _productUnitRepository.GetListTrackedAsync(u => u.ProductId == product.ProductId && u.IsActive == false);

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

            // 🌟 5. إرجاع النتيجة المناسبة بناءً على المورد
            if (hasSupplierWarning)
            {
                return Result<bool>.SuccessWithNote(true,true,"تم تفعيل المنتج بنجاح. ⚠️ تنبيه: المورد المرتبط بهذا المنتج معطل! ستحتاج لتحديث بيانات المنتج قبل إصدار فواتير مشتريات جديدة.");
            }

            return Result<bool>.Success(true);
        }
    }
}
