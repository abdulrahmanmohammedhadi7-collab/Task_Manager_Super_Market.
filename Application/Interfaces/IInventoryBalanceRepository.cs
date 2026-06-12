using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    //تاكد من الكلاس
    public interface IInventoryBalanceRepository : IGenericRepository<InventoryBalance>
    {
        Task<bool> HasPositiveBalanceAsync(int productId);
    }
}
