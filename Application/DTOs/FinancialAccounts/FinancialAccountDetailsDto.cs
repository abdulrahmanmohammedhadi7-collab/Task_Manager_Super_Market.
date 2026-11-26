using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs.FinancialAccounts
{
    public record FinancialAccountDetailsDto(
        int AccountId,
        string AccountName,
        int AccountTypeId,
        string AccountTypeName,
        int BaseCurrencyId,
        string CurrencyCode,
        bool IsSystem,
        bool IsActive,
        decimal TotalInYER,
        decimal TotalOutYER,
        decimal NetBalanceYER,
        DateTime? CreatedAt,
        int CreatedBy,
        DateTime? LastModified,
        int UserModified,
        int? DeactivatedByUserId,
        DateTime? DeactivatedDate
    );
}
