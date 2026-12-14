using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;

namespace Application.Services
{
    public class PurchasePricingService : IPurchasePricingService
    {
        private readonly IGenericRepository<ProductUnit> _unitRepo;

        public PurchasePricingService(IGenericRepository<ProductUnit> unitRepo)
        {
            _unitRepo = unitRepo;
        }

        public async Task<Result<PurchaseCalculationResult>> CalculateTotalsAsync(
            IReadOnlyList<CreatePurchaseInvoiceItemDto> items,
            IReadOnlyList<CreatePurchasePaymentItemDto>? payments,
            decimal exchangeRate)
        {
            // ✅ إصلاح 1: حماية المدخلات الأساسية
            if (items == null || items.Count == 0)
                return Result<PurchaseCalculationResult>.Failure("فاتورة المشتريات يجب أن تحتوي على صنف واحد على الأقل.", 400);

            if (exchangeRate <= 0m)
                return Result<PurchaseCalculationResult>.Failure("سعر الصرف يجب أن يكون أكبر من الصفر.", 400);

            // 1. استخراج أرقام الوحدات المطلوبة بدون تكرار وجلب بياناتها
            var requestedUnitIds = items.Select(i => i.UnitId).Distinct().ToList();

            var unitsData = await _unitRepo.GetAllAsync(
                selector: u => new
                {
                    u.UnitId,
                    u.UnitName,
                    u.IsActive,
                    u.PiecesPerUnit,
                    u.ProductId,
                    ProductName = u.Product.Name,
                    IsProductActive = u.Product.IsActive
                },
                predicate: u => requestedUnitIds.Contains(u.UnitId));

            if (unitsData.Count != requestedUnitIds.Count)
                return Result<PurchaseCalculationResult>.Failure("إحدى وحدات الأصناف المحددة غير موجودة.", 404);

            var unitsDict = unitsData.ToDictionary(u => u.UnitId);

            // 2. فحص فعالية الوحدات وحساب السطور والإجماليات بالعملة الأصلية وباليمني
            var processedItems = new List<ProcessedPurchaseItem>(items.Count);
            decimal totalDiscountOrig = 0m;
            decimal totalTaxOrig = 0m;
            decimal totalAmountOrig = 0m;

            foreach (var req in items)
            {
                var unit = unitsDict[req.UnitId];

                if (!unit.IsActive || !unit.IsProductActive)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"الصنف ({unit.ProductName} - {unit.UnitName}) معطّل حالياً ولا يمكن شراؤه.", 400);

                // ✅ إصلاح 2: فحص سلامة معامل التحويل والكميات والأسعار والضريبة
                if (unit.PiecesPerUnit <= 0m)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"معامل التحويل (PiecesPerUnit) للوحدة ({unit.UnitName}) غير صالح.", 400);

                if (req.Quantity <= 0m || req.BonusQuantity < 0m || req.UnitPrice < 0m)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"بيانات الكمية أو السعر غير صالحة للصنف ({unit.ProductName}).", 400);

                if (req.TaxPercentage < 0m || req.TaxPercentage > 100m)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"نسبة الضريبة يجب أن تكون بين 0 و 100 للصنف ({unit.ProductName}).", 400);

                decimal lineGrossOrig = req.Quantity * req.UnitPrice;

                // ✅ إصلاح 3: رفض الخصم السالب أو الخصم الذي يتجاوز إجمالي السطر
                if (req.DiscountAmount < 0m)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"قيمة الخصم لا يمكن أن تكون سالبة للصنف ({unit.ProductName}).", 400);

                if (req.DiscountAmount > lineGrossOrig)
                    return Result<PurchaseCalculationResult>.Failure(
                        $"قيمة الخصم ({req.DiscountAmount}) تتجاوز إجمالي السطر ({lineGrossOrig}) للصنف ({unit.ProductName}).", 400);

                decimal lineNetBeforeTaxOrig = lineGrossOrig - req.DiscountAmount;
                decimal lineTaxOrig = MoneyCalculator.RoundDecimal(lineNetBeforeTaxOrig * (req.TaxPercentage / 100m));
                decimal lineSubTotalOrig = MoneyCalculator.RoundDecimal(lineNetBeforeTaxOrig + lineTaxOrig);

                decimal lineTaxYER = MoneyCalculator.RoundDecimal(lineTaxOrig * exchangeRate);
                decimal lineSubTotalYER = MoneyCalculator.RoundDecimal(lineSubTotalOrig * exchangeRate);

                // التكلفة الفعلية للوحدة بعد احتساب البونص والخصم والضريبة (IAS 2)
                decimal totalReceivedUnits = req.Quantity + req.BonusQuantity;
                decimal effectiveUnitCostYER = totalReceivedUnits > 0m
                    ? Math.Round(lineSubTotalYER / totalReceivedUnits, 4)
                    : 0m;

                decimal totalBasePieces = Math.Round(totalReceivedUnits * unit.PiecesPerUnit, 3);

                processedItems.Add(new ProcessedPurchaseItem(
                    UnitId: req.UnitId,
                    ProductId: unit.ProductId,
                    ProductName: unit.ProductName,
                    PiecesPerUnitSnapshot: unit.PiecesPerUnit,
                    Quantity: req.Quantity,
                    BonusQuantity: req.BonusQuantity,
                    TotalBasePieces: totalBasePieces,
                    UnitPrice: req.UnitPrice,
                    DiscountAmount: req.DiscountAmount,
                    TaxPercentage: req.TaxPercentage,
                    ExpiryDate: req.ExpiryDate,
                    TaxAmountOriginal: lineTaxOrig,
                    SubTotalOriginal: lineSubTotalOrig,
                    TaxAmountYER: lineTaxYER,
                    SubTotalBaseYER: lineSubTotalYER,
                    EffectiveUnitCostYER: effectiveUnitCostYER
                ));

                totalDiscountOrig = MoneyCalculator.RoundDecimal(totalDiscountOrig + req.DiscountAmount);
                totalTaxOrig = MoneyCalculator.RoundDecimal(totalTaxOrig + lineTaxOrig);
                totalAmountOrig = MoneyCalculator.RoundDecimal(totalAmountOrig + lineSubTotalOrig);
            }

            // 3. فحص سقف الدفعات الفورية وتحديد حالة دفع الفاتورة
            decimal totalPaidNowOrig = payments != null
                ? MoneyCalculator.RoundDecimal(payments.Sum(p => p.Amount))
                : 0m;

            if (totalPaidNowOrig > totalAmountOrig)
                return Result<PurchaseCalculationResult>.Failure(
                    $"مجموع الدفعات الفورية ({totalPaidNowOrig}) يتجاوز إجمالي الفاتورة ({totalAmountOrig}).", 400);

            int paymentStatusId = totalAmountOrig == 0m || totalPaidNowOrig == totalAmountOrig
                ? PaymentStatusConsts.Paid
                : (totalPaidNowOrig == 0m ? PaymentStatusConsts.Credit : PaymentStatusConsts.Partial);

            var result = new PurchaseCalculationResult(
                TotalDiscountOriginal: totalDiscountOrig,
                TotalTaxOriginal: totalTaxOrig,
                TotalAmountOriginal: totalAmountOrig,
                PaymentStatusId: paymentStatusId,
                ProcessedItems: processedItems
            );

            return Result<PurchaseCalculationResult>.Success(result);
        }
    }
}