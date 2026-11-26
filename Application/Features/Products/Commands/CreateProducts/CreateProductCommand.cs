using Application.Common.Models;
using MediatR;

namespace Application.Features.Products.Commands.CreateProducts
{
    public sealed record CreateProductInitialUnitDto(
        string UnitName,                // اسم الوحدة (مثل: حبة، شدة، كرتون)
        string Barcode,                 // باركود الوحدة (فريد على مستوى النظام كله)
        decimal PiecesPerUnit,          // معامل التحويل (1 للوحدة الأساسية، 24 للكرتون...)
        int CurrencyId,                 // عملة تسعير البيع (1 يمني، 3 سعودي...)
        decimal SalePrice,              // سعر البيع بعملة الوحدة
        decimal InitialCostYER = 0m     // التكلفة الافتتاحية المبدئية باليمني (اختياري، 0 حتى أول فاتورة شراء)
    );

    public sealed record CreateProductCommand(
        string Name,
        int CategoryId,
        int? SupplierId,
        int TaxClassId,
        decimal? MinStockLevel,         // اختياري: إذا null يأخذ DEFAULT_MIN_STOCK من Settings
        string? ImagePath,
        bool IsReturnable,
        bool IsQuickItem,
        IReadOnlyList<CreateProductInitialUnitDto> Units
    ) : IRequest<Result<int>>;
}
