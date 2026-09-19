using Domain.Entities;

namespace Application.Interfaces
{

    public interface IOpeningBalanceRepository : IGenericRepository<OpeningBalance>
    {
        // 🌟 דالة تفحص: هل الكيان (מورد أو عميل) لديه أي حركات مالية لاحقة؟
        Task<bool> HasFinancialTransactionsAsync(int? supplierId, int? customerId);
    }
}
