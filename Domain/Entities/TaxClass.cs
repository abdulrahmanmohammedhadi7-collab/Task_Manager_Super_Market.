

namespace Domain.Entities;

public partial class TaxClass 
{
    public int TaxClassId { get; set; }

    public string ClassName { get; set; } = null!;

    public string CalculationType { get; set; } = null!;

    public decimal DefaultRate { get; set; }

    public bool IsSystem { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();

    public virtual ICollection<TaxRateHistory> TaxRateHistories { get; set; } = new List<TaxRateHistory>();

    public virtual User UserModifiedNavigation { get; set; } = null!;

}
