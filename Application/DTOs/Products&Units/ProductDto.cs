

namespace Application.DTOs
{
    public record ProductDto(
     int ProductId,
     string Name,
     string? ImagePath,
     bool IsQuickItem
 );
}
