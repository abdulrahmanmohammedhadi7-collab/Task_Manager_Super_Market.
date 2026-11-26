namespace Application.DTOs.Customers
{
    public record CustomerDetailsDto(
     int CustomerId,
     string Name,
     string Phone,
     bool IsActive,
     decimal CreditLimit,
     decimal OpeningBalance,
     decimal RemainingOpeningBalance,
     decimal TotalCreditSales,
     decimal TotalPayments,
     decimal NetBalance,
     DateTime? CreatedAt,
     int CreatedBy,
     DateTime? LastModified,
     int UserModified,
     int? DeactivatedByUserId,
     DateTime? DeactivatedDate
 );
}
