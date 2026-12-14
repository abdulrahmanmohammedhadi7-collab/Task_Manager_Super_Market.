using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Inventory.Commands.AdjustInventoryStock
{
    public class AdjustInventoryStockCommandHandler : IRequestHandler<AdjustInventoryStockCommand, Result<decimal>>
    {
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<InventoryReason> _reasonRepo;
        private readonly IGenericRepository<InventoryBalance> _balanceRepo;
        private readonly IGenericRepository<InventoryLog> _logRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public AdjustInventoryStockCommandHandler(
            ILocationRepository locationRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<InventoryReason> reasonRepo,
            IGenericRepository<InventoryBalance> balanceRepo,
            IGenericRepository<InventoryLog> logRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _locationRepo = locationRepo;
            _unitRepo = unitRepo;
            _reasonRepo = reasonRepo;
            _balanceRepo = balanceRepo;
            _logRepo = logRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<decimal>> Handle(AdjustInventoryStockCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<decimal>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. فحص فعالية الموقع والوحدة والمنتج وسبب التسوية
            if (!await _locationRepo.AnyAsync(l => l.LocationId == request.LocationId && l.IsActive))
                return Result<decimal>.Failure("الموقع/المخزن المحدد غير موجود أو معطّل.", 400);

            bool isReasonValid = await _reasonRepo.AnyAsync(
                r => r.ReasonTypeId == request.ReasonTypeId && r.IsActive && r.IsAdjustmentAllowed);

            if (!isReasonValid)
                return Result<decimal>.Failure("سبب التسوية المحدد غير موجود أو غير مخصص للتسويات الجردية والإتلاف.", 400);

            var unit = await _unitRepo.GetAsync(
                predicate: u => u.UnitId == request.UnitId && u.IsActive && u.Product.IsActive,
                selector: u => new { u.UnitId, u.ProductId, u.PiecesPerUnit, ProductName = u.Product.Name });

            if (unit == null)
                return Result<decimal>.Failure("وحدة المنتج غير موجودة أو معطّلة.", 404);

            decimal baseChangeQty = Math.Round(request.QuantityChange * unit.PiecesPerUnit, 3);
            if (baseChangeQty == 0m)
                return Result<decimal>.Failure("قيمة التغيير بعد التحويل للوحدة الأساسية تساوي الصفر.", 400);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                // 🔒 قفل المخزون للمنتج قبل قراءة الرصيد وتطبيق التسوية الجردية
                await _unitOfWork.AcquireLocksAsync(
                    new[] { LockKeys.InventoryProduct(unit.ProductId) },
                    cancellationToken);


                var balance = await _balanceRepo.GetTrackedAsync(
                    b => b.LocationId == request.LocationId && b.ProductId == unit.ProductId);

                decimal currentQty = balance?.Quantity ?? 0m;
                decimal newQty = Math.Round(currentQty + baseChangeQty, 3);

                // حماية قيد CK_InventoryBalances_NonNegative (منع الرصيد السالب)
                if (newQty < 0m)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<decimal>.Failure(
                        $"لا يمكن خصم ({Math.Abs(baseChangeQty)} حبة) من الصنف ({unit.ProductName})؛ الرصيد الحالي هو ({currentQty} حبة) فقط!", 400);
                }

                if (balance != null)
                {
                    balance.Quantity = newQty;
                    balance.LastModified = now;
                    balance.UserModified = userId;
                }
                else
                {
                    balance = new InventoryBalance
                    {
                        LocationId = request.LocationId,
                        ProductId = unit.ProductId,
                        Quantity = newQty,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    };
                    await _balanceRepo.AddAsync(balance);
                }

                // توثيق الحركة في InventoryLogs (كل المصادر الخمسة NULL -> مسموح بـ CK_Source_Identity)
                await _logRepo.AddAsync(new InventoryLog
                {
                    UnitId = unit.UnitId,
                    LocationId = request.LocationId,
                    ChangeQuantity = baseChangeQty,
                    BalanceAfterChange = newQty,
                    ReasonTypeId = request.ReasonTypeId,
                    LogDate = now,
                    Notes = request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                });

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<decimal>.Success(
                    newQty,
                    200,
                    $"تم تنفيذ التسوية الجردية للصنف ({unit.ProductName}) بنجاح. الرصيد الجديد: {newQty} حبة.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<decimal>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<decimal>.Failure($"حدث خطأ داخلي أثناء تنفيذ التسوية الجردية: {ex.Message}", 500);
            }
        }
    }
}
