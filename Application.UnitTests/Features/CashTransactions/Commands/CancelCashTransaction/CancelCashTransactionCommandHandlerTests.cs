using Application.Features.CashTransactions.Commands.CancelCashTransaction;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.CashTransactions.Commands.CancelCashTransaction;

public class CancelCashTransactionCommandHandlerTests
{
    private readonly FakeGenericRepository<CashTransaction> _cashRepo;
    private readonly FakeGenericRepository<Period> _periodRepo;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CancelCashTransactionCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 18, 0, 0);
    private const int DefaultUserId = 7;

    public CancelCashTransactionCommandHandlerTests()
    {
        _cashRepo = new FakeGenericRepository<CashTransaction>();
        _periodRepo = new FakeGenericRepository<Period>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CancelCashTransactionCommandHandler(
            _cashRepo,
            _periodRepo,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    // يفحص رفض الإلغاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        _userMock.Setup(u => u.UserId).Returns(userId);
        (await _sut.Handle(new CancelCashTransactionCommand(1), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم توجد الحركة المالية، و409 إذا كانت ملغاة مسبقاً
    [Fact]
    public async Task Handle_WhenTransactionNotFoundOrAlreadyCancelled_ShouldReturn404Or409()
    {
        (await _sut.Handle(new CancelCashTransactionCommand(99), CancellationToken.None)).StatusCode.Should().Be(404);

        _cashRepo.SetData(new CashTransaction { TransactionId = 1, IsActive = false });
        (await _sut.Handle(new CancelCashTransactionCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع إلغاء أي حركة مالية مرتبطة بمستند أصلي (فاتورة بيع/شراء، مرتجع، حزمة سداد، عميل، أو مورد) برمز 409 دون حفظ
    [Theory]
    [InlineData(1, null, null, null, null, null, null)] // PaymentBatchId
    [InlineData(null, 1, null, null, null, null, null)] // OrderId
    [InlineData(null, null, 1, null, null, null, null)] // OrderReturnId
    [InlineData(null, null, null, 1, null, null, null)] // PurchaseInvoiceId
    [InlineData(null, null, null, null, 1, null, null)] // PurchaseReturnId
    [InlineData(null, null, null, null, null, 1, null)] // CustomerId
    [InlineData(null, null, null, null, null, null, 1)] // SupplierId
    public async Task Handle_WhenTransactionIsLinkedToSourceDocument_ShouldReturn409WithoutSaving(
        int? batchId, int? orderId, int? orderRetId, int? purchaseId, int? purchaseRetId, int? custId, int? suppId)
    {
        _cashRepo.SetData(new CashTransaction
        {
            TransactionId = 1,
            IsActive = true,
            PaymentBatchId = batchId,
            OrderId = orderId,
            OrderReturnId = orderRetId,
            PurchaseInvoiceId = purchaseId,
            PurchaseReturnId = purchaseRetId,
            CustomerId = custId,
            SupplierId = suppId
        });

        var result = await _sut.Handle(new CancelCashTransactionCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("يجب إلغاء المستند الأصلي");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص حماية الوردية المغلقة حتى لو كانت حركة التحويل المالي المطلوب إلغاؤها من طرف البنك لكن الطرف الآخر يمس درج الكاشير رقم 1 في وردية مغلقة
    [Fact]
    public async Task Handle_WhenAnyLegOfTransferTouchesMainDrawerInClosedPeriod_ShouldReturn409WithoutSaving()
    {
        var groupId = Guid.NewGuid();
        var drawerLeg = new CashTransaction
        {
            TransactionId = 10,
            TransferGroupId = groupId,
            AccountId = SystemAccountConsts.MainCashAccountId,
            PeriodId = 5,
            IsActive = true
        };
        var bankLeg = new CashTransaction
        {
            TransactionId = 11,
            TransferGroupId = groupId,
            AccountId = 4,
            PeriodId = null,
            IsActive = true
        };
        _cashRepo.SetData(drawerLeg, bankLeg);
        _periodRepo.SetData(new Period { PeriodId = 5, IsClosed = true });

        // المستخدم يحاول إلغاء طرف البنك رقم 11!
        var result = await _sut.Handle(new CancelCashTransactionCommand(11), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("وردية مغلقة");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص نجاح إلغاء حركة مصروف مستقلة (بدون TransferGroupId) وتحديث بيانات التدقيق ودمج سبب الإلغاء
    [Fact]
    public async Task Handle_WhenStandaloneExpenseCancelled_ShouldDeactivateSingleTransactionAndSave()
    {
        var expense = new CashTransaction
        {
            TransactionId = 20,
            AccountId = 3,
            PeriodId = null,
            Notes = "فاتورة كهرباء",
            IsActive = true
        };
        _cashRepo.SetData(expense);

        var result = await _sut.Handle(new CancelCashTransactionCommand(20, Reason: "  إدخال مكرر  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        expense.IsActive.Should().BeFalse();
        expense.DeactivatedByUserId.Should().Be(DefaultUserId);
        expense.DeactivatedDate.Should().Be(_fixedNow);
        expense.Notes.Should().Be("فاتورة كهرباء | [إلغاء]: إدخال مكرر");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص إلغاء قيد تحويل مالي (TransferGroupId): تعطيل الطرفين (الخروج والدخول) معاً في عملية حفظ واحدة وتوثيق السبب على كليهما
    [Fact]
    public async Task Handle_WhenFinancialTransferCancelled_ShouldDeactivateBothLegsTogether()
    {
        var groupId = Guid.NewGuid();
        var legOut = new CashTransaction { TransactionId = 30, TransferGroupId = groupId, AccountId = 1, PeriodId = 5, Notes = "توريد للخزينة", IsActive = true };
        var legIn = new CashTransaction { TransactionId = 31, TransferGroupId = groupId, AccountId = 3, PeriodId = null, Notes = "استلام من الدرج", IsActive = true };

        _cashRepo.SetData(legOut, legIn);
        _periodRepo.SetData(new Period { PeriodId = 5, IsClosed = false }); // الوردية ما زالت مفتوحة

        var result = await _sut.Handle(new CancelCashTransactionCommand(30, Reason: "خطأ مبلغ"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("الطرفين معاً");

        legOut.IsActive.Should().BeFalse();
        legIn.IsActive.Should().BeFalse();
        legOut.DeactivatedByUserId.Should().Be(DefaultUserId);
        legIn.DeactivatedByUserId.Should().Be(DefaultUserId);
        legOut.Notes.Should().Contain("[إلغاء]: خطأ مبلغ");
        legIn.Notes.Should().Contain("[إلغاء]: خطأ مبلغ");

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}