using Application.DTOs;
using Application.DTOs.Suppliers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Entities_Views;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Inferastructure.Repositories
{
    public class SupplierRepository : GenericRepository<Supplier>, ISupplierRepository
    {
        public SupplierRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<SupplierDetailsDto?> GetSupplierDetailsAsync(int supplierId)
        {
            // 1. جلب جميع سطور المورد من الـ View
            var viewData = await _dbContext.ViewSupplierFullDetails
                .AsNoTracking()
                .Where(v => v.SupplierID == supplierId)
                .ToListAsync();

            if (viewData.Count == 0)
                return null;

            // 2. بيانات المورد الأساسية من أول سطر
            var firstRow = viewData[0];

            // 3. إنشاء قائمة الأرصدة
            var balances = viewData
                .Select(v => new SupplierBalanceDto(
                    CurrencyId: v.CurrencyID,
                    CurrencyCode: v.CurrencyCode,
                    Symbol: v.Symbol,
                    OpeningBalance: v.OpeningBalance,
                    TotalPurchases: v.TotalPurchases,
                    TotalPayments: v.TotalPayments,
                    NetBalance: v.NetBalance
                ))
                .ToArray();

            // 4. إنشاء DTO المورد
            return new SupplierDetailsDto(
                SupplierId: firstRow.SupplierID,
                Name: firstRow.Name,
                Phone: firstRow.Phone,
                Notes: firstRow.Notes,
                IsActive: firstRow.IsActive,
                DefaultCurrencyName: firstRow.DefaultCurrencyName,
                DefaultCurrencyId: firstRow.DefaultCurrencyID,
                Balances: balances,
                CreatedBy: firstRow.CreatedBy,
                CreatedAt: firstRow.CreatedAt,
                LastModified: firstRow.LastModified,
                UserModified: firstRow.UserModified,
                DeactivatedByUserId: firstRow.DeactivatedByUserID,
                DeactivatedDate: firstRow.DeactivatedDate
            );
        }

        public async Task<bool> HasAnyOutstandingBalanceAsync(int supplierId)
        {
            // نستخدم الـ View الخاص بالموردين (View_SupplierFullDetails)
            // 🌟 EF Core سيترجمها לـ IF EXISTS سريعة جداً
            return await _dbContext.ViewSupplierFullDetails
                .AsNoTracking()
                .AnyAsync(v => v.SupplierID == supplierId && v.NetBalance != 0);
        }
    }
}
