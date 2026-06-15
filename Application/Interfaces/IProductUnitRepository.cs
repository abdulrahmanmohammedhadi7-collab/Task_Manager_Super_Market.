using Application.DTOs;
using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IProductUnitRepository : IGenericRepository<ProductUnit>
    {
        Task<bool> IsBarcodeUniqueAsync(string barcode, int? excludeUnitId = null);
        Task<IReadOnlyList<ProductUnitDto>> GetUnitsByProductIdDtoAsync(int productId);
        Task<ProductUnitDto?> GetUnitByBarcodeDtoAsync(string barcode);
        Task<bool> IsUnitNameUniqueForProductAsync(int productId, string unitName, int? excludeUnitId = null);
        Task<IReadOnlyList<ProductUnit>> GetUnitsByProductIdAndStatusToUpdateAsync(int productId,bool IsActive);

    }
}
