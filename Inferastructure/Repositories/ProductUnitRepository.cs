using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class ProductUnitRepository : GenericRepository<ProductUnit>, IProductUnitRepository
    {
        public ProductUnitRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<IReadOnlyList<ProductUnit>> GetUnitsByProductIdAndStatusToUpdateAsync(int productId,bool isActive)
        {
            return await _dbContext.ProductUnits
                .Where(u => u.ProductId == productId &&
                            u.IsActive == isActive)
                .ToListAsync();
        }

        public async Task<ProductUnitDto?> GetUnitByBarcodeDtoAsync(string barcode)
        {
            return await _dbContext.ProductUnits
                .Where(u => u.Barcode == barcode && u.IsActive == true)
                .Select(u => new ProductUnitDto
                {
                    UnitId = u.UnitId,
                    ProductId = u.ProductId,
                    ProductName = u.Product.Name,
                    UnitName = u.UnitName,
                    Barcode = u.Barcode,
                    PiecesPerUnit = u.PiecesPerUnit,
                    CurrencySymbol = u.Currency.Symbol,
                    SalePrice = u.SalePrice
                })
                .FirstOrDefaultAsync();
        }

        public async Task<IReadOnlyList<ProductUnitDto>> GetUnitsByProductIdDtoAsync(int productId)
        {
            return await _dbContext.ProductUnits
                .Where(u => u.ProductId == productId && u.IsActive == true)
                .Select(u => new ProductUnitDto
                {
                    UnitId = u.UnitId,
                    ProductId = u.ProductId,
                    ProductName = u.Product.Name,
                    UnitName = u.UnitName,
                    Barcode = u.Barcode,
                    PiecesPerUnit = u.PiecesPerUnit,
                    CurrencySymbol = u.Currency.Symbol,
                    SalePrice = u.SalePrice
                })
                .ToListAsync();
        }


        public async Task<bool> IsBarcodeUniqueAsync(string barcode, int? excludeUnitId = null)
        {
            return !await _dbContext.ProductUnits.AsNoTracking()
                .AnyAsync(u => u.Barcode == barcode && u.IsActive == true && u.UnitId != excludeUnitId);
        }

        public async Task<bool> IsUnitNameUniqueForProductAsync(int productId, string unitName, int? excludeUnitId = null)
        {
            return !await _dbContext.ProductUnits.AsNoTracking()
                .AnyAsync(u => u.ProductId == productId
                            && u.UnitName == unitName
                            && u.IsActive == true
                            && u.UnitId != excludeUnitId);
        }

       
    }

}
