using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierBalances
{
    public class GetSupplierBalancesQueryHandler
        : IRequestHandler<GetSupplierBalancesQuery, IReadOnlyList<SupplierBalanceDto>>
    {
        private readonly ISupplierRepository _repository;

        public GetSupplierBalancesQueryHandler(ISupplierRepository repository)
        {
            _repository = repository;
        }

        public async Task<IReadOnlyList<SupplierBalanceDto>> Handle(GetSupplierBalancesQuery request, CancellationToken cancellationToken)
        {
            // 1. جلب البيانات من الـ View
            var viewData = await _repository.GetAllSupplierBalancesAsync();

            return viewData.Select(v => new SupplierBalanceDto
            {
                SupplierId = v.SupplierId,
                Name = v.Name,
                CurrentBalanceYER = v.CurrentBalanceYer,
                CurrentBalanceSAR = v.CurrentBalanceSar,
                TotalBalanceYER = v.TotalBalanceYer
            }).ToList();
        }
    }

}
