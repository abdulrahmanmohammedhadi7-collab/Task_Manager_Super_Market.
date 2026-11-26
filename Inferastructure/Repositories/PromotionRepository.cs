using Application.DTOs.Promotions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class PromotionRepository : GenericRepository<Promotion>, IPromotionRepository
    {
        public PromotionRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<PagedResult<PromotionListItemDto>> GetPromotionsPagedAsync(
            string? searchTerm,
            int? promoTypeId,
            int? targetId,
            string? timeStatus,
            bool? isActive,
            DateTime currentTime,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.Promotions
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(p => p.PromoName.Contains(term));
            }

            if (promoTypeId.HasValue && promoTypeId.Value > 0)
                query = query.Where(p => p.PromoTypeId == promoTypeId.Value);

            if (targetId.HasValue && targetId.Value > 0)
                query = query.Where(p => p.TargetId == targetId.Value);

            if (isActive.HasValue)
                query = query.Where(p => p.IsActive == isActive.Value);

            // فلتر الحالة الزمنية الذكي (بتوقيت اليمن currentTime)
            if (!string.IsNullOrWhiteSpace(timeStatus))
            {
                string status = timeStatus.Trim().ToUpperInvariant();
                if (status == "ACTIVE_NOW")
                    query = query.Where(p => p.IsActive && p.StartDate <= currentTime && p.EndDate >= currentTime);
                else if (status == "UPCOMING")
                    query = query.Where(p => p.IsActive && p.StartDate > currentTime);
                else if (status == "EXPIRED")
                    query = query.Where(p => p.EndDate < currentTime);
            }

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<PromotionListItemDto>
                {
                    Items = Array.Empty<PromotionListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPageNumber = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPageNumber) pageNumber = maxPageNumber;

            var rawItems = await query
                .OrderByDescending(p => p.IsActive)
                .ThenBy(p => p.Priority)
                .ThenByDescending(p => p.StartDate)
                .ThenByDescending(p => p.PromoId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new
                {
                    p.PromoId,
                    p.PromoName,
                    p.PromoTypeId,
                    PromoTypeName = p.PromoType.TypeName,
                    p.TargetId,
                    TargetName = p.Target.TargetName,
                    p.StartDate,
                    p.EndDate,
                    p.Priority,
                    p.IsActive,
                    ActiveRulesCount = p.PromotionRules.Count(r => r.IsActive),
                    ActiveItemsCount = p.PromotionItems.Count(i => i.IsActive)
                })
                .ToListAsync(cancellationToken);

            var items = rawItems.Select(p => new PromotionListItemDto(
                p.PromoId,
                p.PromoName,
                p.PromoTypeId,
                p.PromoTypeName,
                p.TargetId,
                p.TargetName,
                p.StartDate,
                p.EndDate,
                p.Priority,
                p.IsActive,
                ComputeTimeStatus(p.IsActive, p.StartDate, p.EndDate, currentTime),
                p.ActiveRulesCount,
                p.ActiveItemsCount
            )).ToList();

            return new PagedResult<PromotionListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<PromotionFullDetailsDto?> GetPromotionFullDetailsByIdAsync(
            int promoId,
            DateTime currentTime,
            CancellationToken cancellationToken = default)
        {
            // 1. استعلام الرأس
            var header = await _dbContext.Promotions
                .AsNoTracking()
                .Where(p => p.PromoId == promoId)
                .Select(p => new
                {
                    p.PromoId,
                    p.PromoName,
                    p.PromoTypeId,
                    PromoTypeName = p.PromoType.TypeName,
                    p.TargetId,
                    TargetName = p.Target.TargetName,
                    p.StartDate,
                    p.EndDate,
                    p.Priority,
                    p.IsActive,
                    p.CreatedAt,
                    p.CreatedBy,
                    p.LastModified,
                    p.UserModified,
                    p.DeactivatedByUserId,
                    p.DeactivatedDate
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            // 2. استعلام القواعد مسطحاً ومرتباً تصاعدياً حسب العتبة
            var rules = await _dbContext.PromotionRules
                .AsNoTracking()
                .Where(r => r.PromoId == promoId)
                .OrderByDescending(r => r.IsActive)
                .ThenBy(r => r.ThresholdValue)
                .Select(r => new PromotionRuleDto(
                    r.RuleId,
                    r.PromoId,
                    r.ThresholdValue,
                    r.RewardValue,
                    r.IsActive
                ))
                .ToListAsync(cancellationToken);

            // 3. استعلام العناصر (المنتجات أو الأقسام) مسطحاً
            var items = await _dbContext.PromotionItems
                .AsNoTracking()
                .Where(i => i.PromoID == promoId)
                .OrderByDescending(i => i.IsActive)
                .ThenBy(i => i.PromoItemID)
                .Select(i => new PromotionItemDto(
                    i.PromoItemID,
                    i.PromoID,
                    i.ProductID,
                    i.Product != null ? i.Product.Name : null,
                    i.CategoryID,
                    i.Category != null ? i.Category.Name : null,
                    i.IsActive
                ))
                .ToListAsync(cancellationToken);

            // 4. إحصائية استخدام العرض في فواتير المبيعات (مفيدة جداً لتقييم نجاح العرض!)
            var usageStats = await _dbContext.OrderDetails
                .AsNoTracking()
                .Where(od => od.PromoId == promoId && od.IsActive && od.Order.IsActive)
                .GroupBy(od => od.PromoId)
                .Select(g => new
                {
                    Count = g.Count(),
                    TotalDiscountYER = g.Sum(od => od.DiscountAmount)
                })
                .FirstOrDefaultAsync(cancellationToken);

            return new PromotionFullDetailsDto(
                PromoId: header.PromoId,
                PromoName: header.PromoName,
                PromoTypeId: header.PromoTypeId,
                PromoTypeName: header.PromoTypeName,
                TargetId: header.TargetId,
                TargetName: header.TargetName,
                StartDate: header.StartDate,
                EndDate: header.EndDate,
                Priority: header.Priority,
                IsActive: header.IsActive,
                TimeStatus: ComputeTimeStatus(header.IsActive, header.StartDate, header.EndDate, currentTime),
                OrdersUsageCount: usageStats?.Count ?? 0,
                TotalDiscountGivenYER: MoneyCalculator.RoundDecimal(usageStats?.TotalDiscountYER ?? 0m),
                CreatedAt: header.CreatedAt,
                CreatedBy: header.CreatedBy,
                LastModified: header.LastModified,
                UserModified: header.UserModified,
                DeactivatedByUserId: header.DeactivatedByUserId,
                DeactivatedDate: header.DeactivatedDate,
                Rules: rules,
                Items: items
            );
        }

        private static string ComputeTimeStatus(bool isActive, DateTime startDate, DateTime endDate, DateTime now)
        {
            if (!isActive) return "INACTIVE";
            if (now < startDate) return "UPCOMING";
            if (now > endDate) return "EXPIRED";
            return "ACTIVE_NOW";
        }
    }
}
