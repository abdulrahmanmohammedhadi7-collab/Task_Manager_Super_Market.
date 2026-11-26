
namespace Application.DTOs
{
    public record LowStockProductDto(
      int ProductId,
      string? Name,
      decimal MinStockLevel,
      decimal CurrentTotalQuantity
  );
}
