using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Promotions.Commands.CreatePromotion
{
        public class CreatePromotionCommandHandler : IRequestHandler<CreatePromotionCommand, Result<int>>
        {
            private readonly IGenericRepository<Promotion> _promoRepo;
            private readonly IGenericRepository<PromoType> _promoTypeRepo;
            private readonly IGenericRepository<PromotionTarget> _targetRepo;
            private readonly IProductRepository _productRepo;
            private readonly ICategoryRepository _categoryRepo;
            private readonly IPromotionCacheService _promoCache;
            private readonly IDateTimeProvider _dateTime;
            private readonly ICurrentUserService _user;
            private readonly IUnitOfWork _unitOfWork;

            public CreatePromotionCommandHandler(
                IGenericRepository<Promotion> promoRepo,
                IGenericRepository<PromoType> promoTypeRepo,
                IGenericRepository<PromotionTarget> targetRepo,
                IProductRepository productRepo,
                ICategoryRepository categoryRepo,
                IPromotionCacheService promoCache,
                IDateTimeProvider dateTime,
                ICurrentUserService user,
                IUnitOfWork unitOfWork)
            {
                _promoRepo = promoRepo;
                _promoTypeRepo = promoTypeRepo;
                _targetRepo = targetRepo;
                _productRepo = productRepo;
                _categoryRepo = categoryRepo;
                _promoCache = promoCache;
                _dateTime = dateTime;
                _user = user;
                _unitOfWork = unitOfWork;
            }

            public async Task<Result<int>> Handle(CreatePromotionCommand request, CancellationToken cancellationToken)
            {

                // 1. فحص صحة وفعالية نوع العرض (PromoType) وجلب اسمه لفحص القواعد عليه
                var promoType = await _promoTypeRepo.GetAsync(
                    predicate: pt => pt.PromoTypeId == request.PromoTypeId,
                    selector: pt => new { pt.PromoTypeId, pt.TypeName, pt.IsActive });

                if (promoType == null || !promoType.IsActive)
                    return Result<int>.Failure("نوع العرض المحدد غير موجود أو معطّل.", 400);

                // 2. فحص صحة وفعالية نطاق الاستهداف (PromotionTarget)
                var target = await _targetRepo.GetAsync(
                    predicate: t => t.TargetId == request.TargetId,
                    selector: t => new { t.TargetId, t.TargetName, t.IsActive });

                if (target == null || !target.IsActive)
                    return Result<int>.Failure("نطاق استهداف العرض المحدد غير موجود أو معطّل.", 400);

                if (target.TargetId != PromotionTargetConsts.Product && target.TargetId != PromotionTargetConsts.Category)
                    return Result<int>.Failure("نطاق الاستهداف المدعوم حالياً في محرك العروض هو المنتجات أو الأقسام فقط.", 400);

                // 3. فحص القواعد حسب نوع العرض (لحماية PromotionService من أي خطأ وقت البيع!)
                foreach (var rule in request.Rules)
                {
                    if (promoType.TypeName == PromoTypes.PercentDiscount && rule.RewardValue > 100m)
                    {
                        return Result<int>.Failure("في عروض النسبة المئوية، لا يمكن أن تتجاوز نسبة الخصم 100%.", 400);
                    }

                    if (promoType.TypeName == PromoTypes.BOGO)
                    {
                        if (rule.ThresholdValue <= 0m)
                            return Result<int>.Failure("في عروض (اشترِ X واحصل على Y مجاناً)، يجب أن يكون الحد الأدنى للكمية أكبر من الصفر.", 400);

                        if (rule.ThresholdValue % 1m != 0m || rule.RewardValue % 1m != 0m)
                            return Result<int>.Failure("في عروض (اشترِ X واحصل على Y مجاناً)، يجب أن تكون الكميات أرقاماً صحيحة بدون كسور.", 400);
                    }
                }

                // 4. فحص وجود وفعالية المنتجات أو الأقسام المرسلة حسب نوع الهدف (TargetId)
                var targetIds = request.TargetItemIds.Distinct().ToList();

                if (target.TargetId == PromotionTargetConsts.Product)
                {
                    var activeProducts = await _productRepo.GetAllAsync(
                        selector: p => p.ProductId,
                        predicate: p => targetIds.Contains(p.ProductId) && p.IsActive);

                    if (activeProducts.Count != targetIds.Count)
                        return Result<int>.Failure("أحد المنتجات المحددة للعرض غير موجود أو معطّل.", 400);
                }
                else if (target.TargetId == PromotionTargetConsts.Category)
                {
                    var activeCategories = await _categoryRepo.GetAllAsync(
                        selector: c => c.CategoryId,
                        predicate: c => targetIds.Contains(c.CategoryId) && c.IsActive);

                    if (activeCategories.Count != targetIds.Count)
                        return Result<int>.Failure("أحد الأقسام المحددة للعرض غير موجود أو معطّل.", 400);
                }

                // 5. بناء العرض الكامل (رأس + قواعد + عناصر) وحفظه ككتلة ذرية واحدة عبر UnitOfWork
                DateTime now = _dateTime.Now;

                var promotion = new Promotion
                {
                    PromoName = request.PromoName.Trim(),
                    PromoTypeId = request.PromoTypeId,
                    TargetId = request.TargetId,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                    Priority = request.Priority,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = _user.UserId,
                    LastModified = now,
                    UserModified = _user.UserId
                };

                // إضافة القواعد
                foreach (var rule in request.Rules)
                {
                    promotion.PromotionRules.Add(new PromotionRule
                    {
                        ThresholdValue = rule.ThresholdValue,
                        RewardValue = rule.RewardValue,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    });
                }

                // إضافة العناصر (المنتجات أو الأقسام حسب TargetId -> يحقق قيد CK_PromoItem_Target 100%)
                foreach (int itemId in targetIds)
                {
                    promotion.PromotionItems.Add(new PromotionItem
                    {
                        ProductID = target.TargetId == PromotionTargetConsts.Product ? itemId : null,
                        CategoryID = target.TargetId == PromotionTargetConsts.Category ? itemId : null,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    });
                }

                await _promoRepo.AddAsync(promotion);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 6. مسح الكاش فوراً لكي يرى الكاشير العرض الجديد في نفس اللحظة
                _promoCache.ClearCache();

                return Result<int>.Success(promotion.PromoId, 201, "تم إنشاء العرض الترويجي بقواعده وأصنافه بنجاح.");
            }
        }
    }
