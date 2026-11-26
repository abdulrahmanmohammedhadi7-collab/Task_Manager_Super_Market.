using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class TaxClassRepository: GenericRepository<TaxClass>, ITaxClassRepository
    {
        public TaxClassRepository(AppDbContext context)
            : base(context)
        {
        }
    }
}
