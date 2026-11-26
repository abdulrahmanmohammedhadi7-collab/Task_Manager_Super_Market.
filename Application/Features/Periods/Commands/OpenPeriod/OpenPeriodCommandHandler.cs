using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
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
            IUnitOfWork unitOfWork,IDateTimeProvider dateTime)
        {
            _periodRepo = periodRepo;
            _registerRepo = registerRepo;
            _user = user;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(OpenPeriodCommand request, CancellationToken cancellationToken)
        {

            // 2. فحص صحة الروابط (Register + Location) عبر GetAsync الجاهزة في GenericRepository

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

            // 3. فحص البزنس لوجيك: هل لدى الكاشير وردية مفتوحة حالياً؟ (UIX_OneOpenPeriodPerUser)
            bool userHasOpenPeriod = await _periodRepo.AnyAsync(
                p => p.OpenedByUserId == _user.UserId && !p.IsClosed && p.IsActive);

            if (userHasOpenPeriod)
                return Result<int>.Failure("لديك وردية مفتوحة حالياً بالفعل. لا يمكن فتح أكثر من وردية في نفس الوقت.", 409);

            // 4. تجهيز كيان الوردية
            DateTime now = _dateTime.Now;

            var period = new Period
            {
                RegisterId = request.RegisterId,
                Name = request.Name.Trim(),
                StartDate = now,
                ClosedAt = null,
                OpenedByUserId = _user.UserId,
                ClosedByUserId = null,
                OpeningCashYer = MoneyCalculator.RoundDecimal(request.OpeningCashYER),
                ExpectedCashYer = null,
                ActualCashYer = null,
                ClosingNotes = null,
                IsClosed = false,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId
            };

            await _periodRepo.AddAsync(period);
            await _periodRepo.SaveChangesAsync();

            return Result<int>.Success(period.PeriodId, 201, "تم فتح الوردية بنجاح.");
        }
    }
}
