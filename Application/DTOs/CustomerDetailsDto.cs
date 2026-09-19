

namespace Application.DTOs
{
    public class CustomerDetailsDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public bool IsActive { get; set; }

        public decimal CreditLimit { get; set; }

        public decimal OpeningBalance { get; set; }  
        public decimal TotalCreditSales { get; set; } 
        public decimal TotalPayments { get; set; }    
        public decimal NetBalance  { get; set; }    
        
        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }

        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }

        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        public decimal TotalCreditLimitYER { get; set; }
      
    }
}
