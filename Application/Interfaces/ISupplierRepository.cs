using Domain.Entities;
using Domain.Entities_Views;


namespace Application.Interfaces
{
    public interface ISupplierRepository : IGenericRepository<Supplier>
    {
        Task<bool> IsNameUniqueAsync(string name, int? excludeId = null);
        Task<bool> IsPhoneUniqueAsync(string phone, int? excludeId = null);
        Task<(IReadOnlyList<Supplier> Items, int TotalCount)> SearchSuppliersPagedAsync(string? searchTerm, int pageNumber, int pageSize);
        Task<IReadOnlyList<ViewSupplierBalance>> GetAllSupplierBalancesAsync();
    }
}
