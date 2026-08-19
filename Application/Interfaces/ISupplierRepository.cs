using Domain.Entities;
using Domain.Entities_Views;


namespace Application.Interfaces
{
    public interface ISupplierRepository : IGenericRepository<Supplier>
    {
        Task<IReadOnlyList<ViewSupplierBalance>> GetAllSupplierBalancesAsync();
    }
}
