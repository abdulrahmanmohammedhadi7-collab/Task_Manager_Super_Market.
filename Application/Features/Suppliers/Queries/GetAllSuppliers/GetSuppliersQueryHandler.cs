using Application.Common.Models;
using Application.DTOs.Suppliers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetAllSuppliers
{
    public class GetSuppliersQueryHandler : IRequestHandler<GetSuppliersQuery, Result <IReadOnlyList<SupplierListItemDto>>>
    {
        private readonly IGenericRepository<ViewSupplierFullDetails> _supplierViewRepo;

        public GetSuppliersQueryHandler(IGenericRepository<ViewSupplierFullDetails> repository)
        {
            _supplierViewRepo = repository;
        }

        public async Task<Result<IReadOnlyList<SupplierListItemDto>>> Handle(GetSuppliersQuery request,CancellationToken cancellationToken)
        {
            var rows = await _supplierViewRepo.GetAllAsync(
              selector: v => new
              {
                  v.SupplierID,
                  v.Name,
                  v.Phone,
                  v.DefaultCurrencyID,
                  v.DefaultCurrencyName,
                  v.IsActive,
                  v.CurrencyID,
                  v.CurrencyCode,
                  v.Symbol,
                  v.NetBalance
              },
           orderBy: q => q.OrderBy(v => v.Name).ThenBy(v => v.CurrencyID));

            var suppliers = rows
                .GroupBy(r => r.SupplierID)
                .Select(g =>
                {
                    var first = g.First();
                    return new SupplierListItemDto
                    {
                        SupplierId = first.SupplierID,
                        Name = first.Name,
                        Phone = first.Phone,
                        DefaultCurrencyId = first.DefaultCurrencyID,
                        DefaultCurrencyName = first.DefaultCurrencyName,
                        IsActive = first.IsActive,
                        Balances = g.Select(x => new SupplierCurrencyBalanceBriefDto(
                            x.CurrencyID,
                            x.CurrencyCode,
                            x.Symbol,
                            x.NetBalance
                        )).ToList()
                    };
                })
                .ToList();

            return Result<IReadOnlyList<SupplierListItemDto>>.Success(suppliers, 200, "تم جلب قائمة الموردين بنجاح.");
        }
    }
}

