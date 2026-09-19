using Application.DTOs;
using Domain.Entities;
using Domain.Entities_Views;


namespace Application.Interfaces
{
    public interface ISupplierRepository : IGenericRepository<Supplier>
    {
        Task<SupplierDetailsDto?> GetSupplierDetailsAsync(int supplierId);
        // 🌟 تُرجع True إذا كان المورد مديناً أو دائناً بأي عملة
        Task<bool> HasAnyOutstandingBalanceAsync(int supplierId);
    }
}
