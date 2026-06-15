using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface ICurrencyRepository : IGenericRepository<Currency>
    {

        Task<bool> IsCodeUniqueAsync(string code, int? excludeId = null);

        Task<bool> IsNameUniqueAsync(string name, int? excludeId = null);

    }
}
