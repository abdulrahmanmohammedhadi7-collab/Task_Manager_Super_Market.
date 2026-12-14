using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Exceptions;
using Domain.Entities;
using MediatR;

namespace Application.Features.Periods.Commands.OpenNewPeriod
{
    public class OpenPeriodCommandHandler : IRequestHandler<OpenPeriodCommand, Result<int>>
    {
        private readonly IPeriodRepository _periodRepo;
        private readonly IGenericRepository<Register> _registerRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;

        public OpenPeriodCommandHandler(
            IPeriodRepository periodRepo,
            IGenericRepository<Register> registerRepo,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            IDateTimeProvider dateTime)
        {
            _periodRepo = periodRepo;
            _registerRepo = registerRepo;
            _user = user;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(OpenPeriodCommand request, CancellationToken cancellationToken)
        {
            // ✅ إصلاح 1: فحص صلاحية المستخدم والمدخلات الأساسية
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            if (string.IsNullOrWhiteSpace(request.Name))
                return Result<int>.Failure("اسم الوردية مطلوب.", 400);

            if (request.OpeningCashYER < 0m)
                return Result<int>.Failure("الرصيد الافتتاحي للصندوق لا يمكن أن يكون سالباً.", 400);

            // 2. فحص صحة الروابط (Register + Location)
            var registerStatus = await _registerRepo.GetAsync(
                predicate: r => r.RegisterId == request.RegisterId,
                selector: r => new
                {
                    IsRegisterActive = r.IsActive,
                    IsLocationActive = r.Location.IsActive
                });

            if (registerStatus == null)
                return Result<int>.Failure("جهاز الكاشير المطلوب غير موجود.", 404);

            if (!registerStatus.IsRegisterActive)
                return Result<int>.Failure("جهاز الكاشير هذا معطّل حالياً ولا يمكن فتح وردية عليه.", 400);

            if (!registerStatus.IsLocationActive)
                return Result<int>.Failure("الفرع التابع له هذا الجهاز معطّل حالياً.", 400);

            // 3. فحص هل لدى الكاشير وردية مفتوحة حالياً؟ (UIX_OneOpenPeriodPerUser)
            bool userHasOpenPeriod = await _periodRepo.AnyAsync(
                p => p.OpenedByUserId == userId && !p.IsClosed && p.IsActive);

            if (userHasOpenPeriod)
                return Result<int>.Failure("لديك وردية مفتوحة حالياً بالفعل. لا يمكن فتح أكثر من وردية في نفس الوقت.", 409);

            // ✅ إصلاح 2: فحص هل على جهاز الكاشير نفسه وردية مفتوحة حالياً لمستخدم آخر؟
            bool registerHasOpenPeriod = await _periodRepo.AnyAsync(
                p => p.RegisterId == request.RegisterId && !p.IsClosed && p.IsActive);

            if (registerHasOpenPeriod)
                return Result<int>.Failure("جهاز الكاشير هذا عليه وردية مفتوحة حالياً بالفعل؛ يجب إغلاقها أولاً.", 409);

            // 4. فتح ترانزاكشن وقفل المستخدم والجهاز معاً لمنع سباق فتح ورديتين متزامنتين
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                await _unitOfWork.AcquireLocksAsync(
                    new[]
                    {
                        LockKeys.PeriodOpenUser(userId),
                        LockKeys.PeriodOpenRegister(request.RegisterId)
                    },
                    cancellationToken);

                // إعادة فحص صارمة داخل القفل
                if (await _periodRepo.AnyAsync(p => p.OpenedByUserId == userId && !p.IsClosed && p.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<int>.Failure("لديك وردية مفتوحة حالياً بالفعل. لا يمكن فتح أكثر من وردية في نفس الوقت.", 409);
                }

                if (await _periodRepo.AnyAsync(p => p.RegisterId == request.RegisterId && !p.IsClosed && p.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<int>.Failure("جهاز الكاشير هذا عليه وردية مفتوحة حالياً بالفعل؛ يجب إغلاقها أولاً.", 409);
                }

                DateTime now = _dateTime.Now;

                var period = new Period
                {
                    RegisterId = request.RegisterId,
                    Name = request.Name.Trim(),
                    StartDate = now,
                    ClosedAt = null,
                    OpenedByUserId = userId,
                    ClosedByUserId = null,
                    OpeningCashYer = MoneyCalculator.RoundDecimal(request.OpeningCashYER),
                    ExpectedCashYer = null,
                    ActualCashYer = null,
                    ClosingNotes = null,
                    IsClosed = false,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                await _periodRepo.AddAsync(period);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<int>.Success(period.PeriodId, 201, "تم فتح الوردية بنجاح.");
            }
            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<int>.Failure(ex.Message, 409);
            }
            catch
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }

                // تعافٍ احتياطي إذا وقع تصادم على الـ Filtered Unique Index
                if (await _periodRepo.AnyAsync(p => p.OpenedByUserId == userId && !p.IsClosed && p.IsActive))
                    return Result<int>.Failure("لديك وردية مفتوحة حالياً بالفعل. لا يمكن فتح أكثر من وردية في نفس الوقت.", 409);

                if (await _periodRepo.AnyAsync(p => p.RegisterId == request.RegisterId && !p.IsClosed && p.IsActive))
                    return Result<int>.Failure("جهاز الكاشير هذا عليه وردية مفتوحة حالياً بالفعل؛ يجب إغلاقها أولاً.", 409);

                throw;
            }
        }
    }
}
