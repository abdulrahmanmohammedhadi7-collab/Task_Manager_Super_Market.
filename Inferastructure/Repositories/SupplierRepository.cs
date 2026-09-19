using Application.DTOs;
using Application.Interfaces;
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
            // 1. نجلب כל سطور הـ View التي تخص هذا المورد (كل سطر يمثل عملة مختلفة)
            var viewData = await _dbContext.ViewSupplierFullDetails
                .AsNoTracking()
                .Where(v => v.SupplierID == supplierId)
                .ToListAsync();

            if (!viewData.Any()) return null; // المورد غير موجود

            // 2. נأخذ بيانات המورد מן السطر الأول (لأنها مكررة في كل السطور)
            var firstRow = viewData.First();

            var dto = new SupplierDetailsDto
            {
                SupplierId = firstRow.SupplierID,
                Name = firstRow.Name,
                Phone = firstRow.Phone,
                Notes = firstRow.Notes,
                DefaultCurrencyId = firstRow.DefaultCurrencyID,
                DefaultCurrencyName = firstRow.DefaultCurrencyName,
                IsActive = firstRow.IsActive,
                CreatedAt = firstRow.CreatedAt,
                CreatedBy = firstRow.CreatedBy,
                LastModified = firstRow.LastModified,
                UserModified = firstRow.UserModified,
                DeactivatedByUserId = firstRow.DeactivatedByUserID,
                DeactivatedDate = firstRow.DeactivatedDate,

                // 3. 🌟 نأخذ كل السطور ونحولها لقائمة أرصدة
                Balances = viewData.Select(v => new SupplierBalanceDto
                {
                    CurrencyId = v.CurrencyID,
                    CurrencyCode = v.CurrencyCode,
                    Symbol = v.Symbol,
                    OpeningBalance = v.OpeningBalance,
                    TotalPurchases = v.TotalPurchases,
                    TotalPayments = v.TotalPayments,
                    NetBalance = v.NetBalance,

                }).ToArray()
            };

            return dto;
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
