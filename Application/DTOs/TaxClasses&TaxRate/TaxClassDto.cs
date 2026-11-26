

namespace Application.DTOs
{ 
public record TaxClassDto(
    int TaxClassId,
    string ClassName,
    string CalculationType,
    decimal DefaultRate,
    string? Description,
    bool IsActive,
    bool IsSystem
);
}
