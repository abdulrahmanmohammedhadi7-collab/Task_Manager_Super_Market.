using Application.DTOs.Customers;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;
using System.Linq.Expressions;

namespace Application.UnitTests.Services
{
    public class PaymentProcessingServiceTests
    {
        private readonly Mock<IGenericRepository<PaymentBatch>> _batchRepoMock;
        private readonly Mock<IGenericRepository<CashTransaction>> _cashTransRepoMock;
        private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
        private readonly Mock<IPaymentMethodCacheService> _paymentMethodCacheMock;
        private readonly Mock<ICustomerRepository> _customerRepoMock;
        private readonly Mock<IFinancialAccountRepository> _financialAccountRepoMock;
        private readonly Mock<IDateTimeProvider> _dateTimeMock;

        private readonly PaymentProcessingService _sut;
        private readonly DateTime _fixedNow = new(2026, 3, 25, 16, 0, 0);

        public PaymentProcessingServiceTests()
        {
            _batchRepoMock = new Mock<IGenericRepository<PaymentBatch>>();
            _cashTransRepoMock = new Mock<IGenericRepository<CashTransaction>>();
            _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
            _paymentMethodCacheMock = new Mock<IPaymentMethodCacheService>();
            _customerRepoMock = new Mock<ICustomerRepository>();
            _financialAccountRepoMock = new Mock<IFinancialAccountRepository>();
            _dateTimeMock = new Mock<IDateTimeProvider>();

            _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);

            // التجهيز الافتراضي لطرق الدفع النشطة في الكاش
            SetupDefaultPaymentMethods();

            // التجهيز الافتراضي لعدم تكرار رقم المرجع
            _cashTransRepoMock
                .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
                .ReturnsAsync(false);

            // التجهيز الافتراضي لرصيد درج الصندوق الرئيسي
            SetupDrawerBalance(50_000m);

            _sut = new PaymentProcessingService(
                _batchRepoMock.Object,
                _cashTransRepoMock.Object,
                _allocationRepoMock.Object,
                _paymentMethodCacheMock.Object,
                _customerRepoMock.Object,
                _financialAccountRepoMock.Object,
                _dateTimeMock.Object);
        }

        #region 1. سيناريوهات الدين الكامل (بدون دفعات)

        // يفحص رفض تسجيل فاتورة آجلة (دين كامل) لزبون عابر غير مسجل في النظام
        [Fact]
        public async Task ProcessPaymentsAsync_WhenFullCreditAndCustomerIsNull_ShouldReturnFailure()
        {
            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 1, totalOrderAmountYER: 10_000m, payments: null,
                periodId: 5, cashierId: 2, customerId: null, notes: "", activeExchangeRates: new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("زبون عابر");
            _batchRepoMock.Verify(r => r.AddAsync(It.IsAny<PaymentBatch>()), Times.Never);
        }

        // يفحص رفض الدين الكامل إذا كان العميل غير موجود في قاعدة البيانات أو حسابه موقوف
        [Theory]
        [InlineData(false)] // العميل غير موجود (null)
        [InlineData(true)]  // العميل موجود لكنه موقوف (IsActive = false)
        public async Task ProcessPaymentsAsync_WhenFullCreditAndCustomerNotFoundOrInactive_ShouldReturnFailure(bool customerExistsButInactive)
        {
            // Arrange
            CustomerDetailsDto? customer = customerExistsButInactive
                ? CreateCustomer(isActive: false, creditLimit: 50_000m, netBalance: 10_000m)
                : null;

            _customerRepoMock
                .Setup(r => r.GetCustomerDetailsWithBalanceAsync(10))
                .ReturnsAsync(customer);

            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 1, totalOrderAmountYER: 10_000m, payments: new List<CreateOrderPaymentCommand>(),
                periodId: 5, cashierId: 2, customerId: 10, notes: "", activeExchangeRates: new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("غير موجود أو حسابه موقوف");
        }

        // يفحص رفض الدين الكامل عندما يتجاوز إجمالي ديون العميل الحد الائتماني المسموح به
        [Fact]
        public async Task ProcessPaymentsAsync_WhenFullCreditExceedsCreditLimit_ShouldReturnFailure()
        {
            // Arrange:
            // السقف 20,000. الـ View يعيد NetBalance = 25,000 (شاملاً الفاتورة الحالية 10,000)
            // الرصيد السابق = 25,000 - 10,000 = 15,000، ومع الدين الجديد 10,000 يصبح 25,000 > 20,000
            var customer = CreateCustomer(isActive: true, creditLimit: 20_000m, netBalance: 25_000m);
            _customerRepoMock.Setup(r => r.GetCustomerDetailsWithBalanceAsync(10)).ReturnsAsync(customer);

            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 1, totalOrderAmountYER: 10_000m, payments: null,
                periodId: 5, cashierId: 2, customerId: 10, notes: "", activeExchangeRates: new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("سيتجاوز الحد الائتماني");
            _batchRepoMock.Verify(r => r.AddAsync(It.IsAny<PaymentBatch>()), Times.Never);
        }

        // يفحص نجاح الدين الكامل عندما يكون ضمن السقف الائتماني (أو مساوياً له تماماً) دون إنشاء حزمة دفع أو سندات
        [Fact]
        public async Task ProcessPaymentsAsync_WhenFullCreditWithinCreditLimit_ShouldReturnCreditResultWithoutCreatingBatch()
        {
            // Arrange: السقف 25,000 والرصيد الإجمالي المتوقع 25,000 بالضبط (حد فاصل مسموح)
            var customer = CreateCustomer(isActive: true, creditLimit: 25_000m, netBalance: 25_000m);
            _customerRepoMock.Setup(r => r.GetCustomerDetailsWithBalanceAsync(10)).ReturnsAsync(customer);

            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 1, totalOrderAmountYER: 10_000m, payments: null,
                periodId: 5, cashierId: 2, customerId: 10, notes: "", activeExchangeRates: new());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
            result.Data.TotalPaidYER.Should().Be(0m);
            result.Data.ReturnedChangeYER.Should().Be(0m);
            result.Data.RemainingDebtYER.Should().Be(10_000m);

            _paymentMethodCacheMock.Verify(c => c.GetActivePaymentMethodsAsync(), Times.Never);
            _batchRepoMock.Verify(r => r.AddAsync(It.IsAny<PaymentBatch>()), Times.Never);
            _cashTransRepoMock.Verify(r => r.AddAsync(It.IsAny<CashTransaction>()), Times.Never);
        }

        #endregion

        #region 2. سيناريوهات حماية الكاش وطرق الدفع والحسابات والمرجع

        // يفحص فشل العملية عند عدم وجود أي طرق دفع مفعلة في الكاش
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPaymentMethodsCacheIsEmpty_ShouldReturnFailure()
        {
            // Arrange
            _paymentMethodCacheMock
                .Setup(c => c.GetActivePaymentMethodsAsync())
                .ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>());

            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(5_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا توجد طرق دفع مفعلة");
        }

        // يفحص رفض الدفع إذا كانت طريقة الدفع المختارة غير موجودة أو غير مفعلة في الكاش
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPaymentMethodNotFoundInCache_ShouldReturnFailure()
        {
            // Arrange
            var payments = new List<CreateOrderPaymentCommand>
        {
            new(MethodId: 99, AccountId: 1, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: null, Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("99");
            _cashTransRepoMock.Verify(r => r.AddAsync(It.IsAny<CashTransaction>()), Times.Never);
        }

        // يفحص رفض الدفع إذا كانت الطريقة تتطلب رقم مرجع (مثل التحويل البنكي) ولم يتم إدخاله
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ProcessPaymentsAsync_WhenMethodRequiresReferenceAndReferenceIsMissing_ShouldReturnFailure(string? reference)
        {
            // Arrange
            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: reference, Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("تتطلب إدخال رقم العملية");
        }

        // يفحص رفض الدفع غير النقدي إذا كان الحساب المالي المختار غير موجود أو معطلاً
        [Theory]
        [InlineData(false)] // الحساب غير موجود
        [InlineData(true)]  // الحساب موجود لكنه معطل
        public async Task ProcessPaymentsAsync_WhenNonCashAccountNotFoundOrInactive_ShouldReturnFailure(bool existsButInactive)
        {
            // Arrange
            if (existsButInactive)
            {
                SetupFinancialAccounts(new FinancialAccount { AccountId = 4, IsActive = false, AccountTypeId = AccountTypeConsts.Bank });
            }
            else
            {
                SetupFinancialAccounts(); // فارغ
            }

            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: "REF-100", Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("غير موجود أو معطل");
        }

        // يفحص رفض الدفع إذا كان نوع الحساب المالي لا يتوافق مع طريقة الدفع (مثلاً تحويل بنكي إلى صندوق نقدي)
        [Fact]
        public async Task ProcessPaymentsAsync_WhenNonCashAccountIsIncompatibleWithMethod_ShouldReturnFailure()
        {
            // Arrange: الحساب رقم 1 هو صندوق نقدي (Cash) بينما طريقة الدفع تحويل بنكي (BankTransfer)
            SetupFinancialAccounts(new FinancialAccount { AccountId = 1, IsActive = true, AccountTypeId = AccountTypeConsts.Cash });

            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 1, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: "REF-200", Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا يتوافق مع طريقة الدفع");
        }

        // يفحص رفض رقم المرجع إذا كان مستخدماً مسبقاً على نفس الحساب وطريقة الدفع (مع قص المسافات الزائدة)
        [Fact]
        public async Task ProcessPaymentsAsync_WhenReferenceNumberAlreadyExistsAfterTrim_ShouldReturnFailure()
        {
            // Arrange
            SetupFinancialAccounts(new FinancialAccount
            {
                AccountId = 4,
                IsActive = true,
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = CurrencyConsts.YER // 👈 أضف هذا فقط!
            });
            var existingTx = new CashTransaction
            {
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = 4,
                ReferenceNumber = "REF-999",
                IsActive = true
            };

            _cashTransRepoMock
                .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
                .ReturnsAsync((Expression<Func<CashTransaction, bool>> pred) => pred.Compile()(existingTx));

            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: "  REF-999  ", Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("مستخدم مسبقاً");
            _cashTransRepoMock.Verify(r => r.AddAsync(It.IsAny<CashTransaction>()), Times.Never);
        }

        // يفحص إجبار توجيه الدفع النقدي (كاش) إلى الصندوق الرئيسي دائماً حتى لو أرسل الطلب رقم حساب آخر
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPaymentMethodIsCash_ShouldForceMainCashAccountId()
        {
            // Arrange: الطلب يرسل AccountId = 99 لكن الطريقة كاش
            var addedTransactions = CaptureAddedCashTransactions();
            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.Cash, AccountId: 99, CurrencyId: CurrencyConsts.YER, Amount: 5_000m, ReferenceNumber: null, Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(1, 5_000m, payments, 5, 2, null, "", new());

            // Assert
            result.IsSuccess.Should().BeTrue();
            addedTransactions.Should().ContainSingle();
            addedTransactions[0].AccountId.Should().Be(SystemAccountConsts.MainCashAccountId);
        }

        #endregion

        #region 3. سيناريوهات الدفع المطابق، العملات الأجنبية، والدفع المختلط

        // يفحص السداد الكامل المطابق للفاتورة بالريال اليمني والتحقق من كل حقول الحزمة والسند والتخصيص
        [Fact]
        public async Task ProcessPaymentsAsync_WhenExactCashPaymentInYER_ShouldSucceedAndCreateBatchTransactionAndAllocation()
        {
            // Arrange
            var addedBatches = CaptureAddedBatches();
            var addedTransactions = CaptureAddedCashTransactions();
            var addedAllocations = CaptureAddedAllocations();

            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(12_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 55, totalOrderAmountYER: 12_000m, payments: payments,
                periodId: 7, cashierId: 3, customerId: null, notes: "", activeExchangeRates: new());

            // Assert: النتيجة المالية
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            result.Data.TotalPaidYER.Should().Be(12_000m);
            result.Data.ReturnedChangeYER.Should().Be(0m);
            result.Data.RemainingDebtYER.Should().Be(0m);

            // Assert: حزمة الدفع
            addedBatches.Should().ContainSingle();
            var batch = addedBatches[0];
            batch.PeriodID.Should().Be(7);
            batch.BatchType.Should().Be(BatchTypes.CustomerReceipt);
            batch.Notes.Should().Be("سداد مبيعات الوردية 7");
            batch.BatchDate.Should().Be(_fixedNow);
            batch.CreatedBy.Should().Be(3);

            // Assert: سند القبض
            addedTransactions.Should().ContainSingle();
            var tx = addedTransactions[0];
            tx.OrderId.Should().Be(55);
            tx.TransactionType.Should().Be(TransactionTypes.Receipt);
            tx.CashFlowDirection.Should().Be(CashFlowDirections.In);
            tx.IsIncome.Should().BeTrue();
            tx.OriginalAmount.Should().Be(12_000m);
            tx.ExchangeRateUsed.Should().Be(1m);
            tx.AmountYer.Should().Be(12_000m);
            tx.PaymentBatch.Should().BeSameAs(batch);

            // Assert: التخصيص
            addedAllocations.Should().ContainSingle();
            addedAllocations[0].OrderID.Should().Be(55);
            addedAllocations[0].AllocatedAmount.Should().Be(12_000m);
            addedAllocations[0].CashTransaction.Should().BeSameAs(tx);
            addedAllocations[0].PaymentBatch.Should().BeSameAs(batch);
        }

        // يفحص السداد بعملة أجنبية مع التحويل بسعر الصرف النشط وحفظ اللقطة المالية بدقة
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPaymentInForeignCurrency_ShouldConvertUsingExchangeRateAndRound()
        {
            // Arrange: عملة أجنبية (2 = دولار) بسعر صرف 530.5 -> 20 × 530.5 = 10,610 يمني
            const int foreignCurrencyId = 2;
            var exchangeRates = new Dictionary<int, decimal> { [foreignCurrencyId] = 530.5m };

            var addedTransactions = CaptureAddedCashTransactions();
            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, foreignCurrencyId, Amount: 20m, ReferenceNumber: null, Notes: "دفع دولار")
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(
                orderId: 56, totalOrderAmountYER: 10_610m, payments: payments,
                periodId: 7, cashierId: 3, customerId: null, notes: "فاتورة دولار", activeExchangeRates: exchangeRates);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            result.Data.TotalPaidYER.Should().Be(10_610m);

            addedTransactions.Should().ContainSingle();
            addedTransactions[0].CurrencyId.Should().Be(foreignCurrencyId);
            addedTransactions[0].OriginalAmount.Should().Be(20m);
            addedTransactions[0].ExchangeRateUsed.Should().Be(530.5m);
            addedTransactions[0].AmountYer.Should().Be(10_610m);
            addedTransactions[0].Notes.Should().Be("دفع دولار");
        }

        // يفحص الدفع المختلط (كاش + تحويل بنكي) والتأكد من إنشاء حزمة واحدة وسندي قبض وتخصيصين صحيحين
        [Fact]
        public async Task ProcessPaymentsAsync_WhenMixedPaymentsCashAndBankTransfer_ShouldCreateSingleBatchTwoTransactionsAndTwoAllocations()
        {
            // Arrange: فاتورة 15,000 -> 5,000 كاش + 10,000 تحويل بنكي
            SetupFinancialAccounts(new FinancialAccount
            {
                AccountId = 4,
                IsActive = true,
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = CurrencyConsts.YER // 👈 أضف هذا فقط!
            });
            var addedBatches = CaptureAddedBatches();
            var addedTransactions = CaptureAddedCashTransactions();
            var addedAllocations = CaptureAddedAllocations();

            var payments = new List<CreateOrderPaymentCommand>
        {
            CreateCashPayment(5_000m),
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 10_000m, ReferenceNumber: "TR-101", Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(57, 15_000m, payments, 7, 3, null, "", new());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            result.Data.TotalPaidYER.Should().Be(15_000m);

            addedBatches.Should().ContainSingle();
            addedTransactions.Should().HaveCount(2);
            addedAllocations.Should().HaveCount(2);
            addedAllocations.Sum(a => a.AllocatedAmount).Should().Be(15_000m);
        }

        #endregion

        #region 4. سيناريوهات الدفع الزائد وإرجاع الباقي (Change)

        // يفحص منع تجاوز المبلغ المدفوع عبر التحويل البنكي أو الشبكة لقيمة الفاتورة (لا يُخرج باقي كاش على تحويل زائد)
        [Fact]
        public async Task ProcessPaymentsAsync_WhenOverpaymentExceedsCashTendered_ShouldReturnFailure()
        {
            // Arrange: فاتورة 10,000 والعميل حوّل 12,000 عبر البنك بدون كاش (الباقي 2,000 > الكاش المسلم 0)
            SetupFinancialAccounts(new FinancialAccount
            {
                AccountId = 4,
                IsActive = true,
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = CurrencyConsts.YER // 👈 أضف هذا فقط!
            });
            var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 12_000m, ReferenceNumber: "TR-555", Notes: null)
        };

            // Act
            var result = await _sut.ProcessPaymentsAsync(58, 10_000m, payments, 7, 3, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا يمكن أن يتجاوز المبلغ المدفوع عبر التحويل البنكي أو الشبكة");
        }

        // يفحص فشل إرجاع الباقي إذا كان رصيد درج الصندوق الرئيسي (مع النقد المسلم) غير كافٍ لتغطية الباقي
        [Fact]
        public async Task ProcessPaymentsAsync_WhenDrawerBalanceIsInsufficientForChange_ShouldReturnFailure()
        {
            // Arrange: رصيد الدرج سالب (-9,000)، العميل دفع 10,000 كاش لفاتورة 8,000 -> الباقي 2,000 > (-9,000 + 10,000 = 1,000)
            SetupDrawerBalance(-9_000m);
            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(10_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(59, 8_000m, payments, 7, 3, null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("رصيد درج الوردية الحالية").And.Contain("لا يكفي");
        }

        // يفحص الدفع الزائد نقداً: سقف التخصيص بقيمة الفاتورة فقط، إنشاء سند صرف باقي آلي باليمني، وإرجاع صافي المدفوع والباقي
        [Fact]
        public async Task ProcessPaymentsAsync_WhenCashOverpayment_ShouldCapAllocationAndCreateChangeOutTransaction()
        {
            // Arrange: فاتورة 18,000 ودفع العميل 20,500 كاش -> الباقي 2,500
            var addedTransactions = CaptureAddedCashTransactions();
            var addedAllocations = CaptureAddedAllocations();

            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(20_500m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(60, 18_000m, payments, 7, 3, null, "", new());

            // Assert: النتيجة المالية
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            result.Data.TotalPaidYER.Should().Be(18_000m); // الصافي المستقر لصالح الفاتورة
            result.Data.ReturnedChangeYER.Should().Be(2_500m);
            result.Data.RemainingDebtYER.Should().Be(0m);

            // Assert: التخصيص يأخذ 18,000 فقط وليس 20,500
            addedAllocations.Should().ContainSingle();
            addedAllocations[0].AllocatedAmount.Should().Be(18_000m);

            // Assert: وجود سندين (سند قبض 20,500 + سند صرف باقي 2,500)
            addedTransactions.Should().HaveCount(2);

            var receiptTx = addedTransactions[0];
            receiptTx.TransactionType.Should().Be(TransactionTypes.Receipt);
            receiptTx.CashFlowDirection.Should().Be(CashFlowDirections.In);
            receiptTx.AmountYer.Should().Be(20_500m);

            var changeOutTx = addedTransactions[1];
            changeOutTx.TransactionType.Should().Be(TransactionTypes.Change);
            changeOutTx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
            changeOutTx.IsIncome.Should().BeFalse();
            changeOutTx.CurrencyId.Should().Be(CurrencyConsts.YER);
            changeOutTx.MethodId.Should().Be(PaymentMethodConsts.Cash);
            changeOutTx.AccountId.Should().Be(SystemAccountConsts.MainCashAccountId);
            changeOutTx.OriginalAmount.Should().Be(2_500m);
            changeOutTx.AmountYer.Should().Be(2_500m);
            changeOutTx.OrderId.Should().Be(60);
        }

        #endregion

        #region 5. سيناريوهات الدفع الجزئي (Partial Payment)

        // يفحص رفض السداد الجزئي لزبون عابر لأنه يترك ديناً متبقياً بدون حساب عميل
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPartialPaymentForWalkInCustomer_ShouldReturnFailure()
        {
            // Arrange: فاتورة 10,000 والمدفوع 4,000 فقط لزبون عابر (customerId = null)
            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(4_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(61, 10_000m, payments, 7, 3, customerId: null, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("زبون عابر");
        }

        // يفحص رفض السداد الجزئي إذا كان الدين المتبقي من الفاتورة يجعل العميل يتجاوز السقف الائتماني
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPartialPaymentRemainingDebtExceedsCreditLimit_ShouldReturnFailure()
        {
            // Arrange:
            // فاتورة 10,000، دفع منها 4,000 -> الدين المتبقي 6,000
            // الـ NetBalance من الـ View = 25,000 (شاملاً الفاتورة 10,000) -> الدين السابق 15,000
            // الدين المتوقع = 15,000 + 6,000 = 21,000 > السقف 20,000
            var customer = CreateCustomer(isActive: true, creditLimit: 20_000m, netBalance: 25_000m);
            _customerRepoMock.Setup(r => r.GetCustomerDetailsWithBalanceAsync(10)).ReturnsAsync(customer);

            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(4_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(62, 10_000m, payments, 7, 3, customerId: 10, "", new());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("سيتجاوز الحد الائتماني");
        }

        // يفحص نجاح السداد الجزئي ضمن السقف الائتماني وإرجاع حالة (Partial) مع حساب الدين المتبقي بدقة
        [Fact]
        public async Task ProcessPaymentsAsync_WhenPartialPaymentWithinCreditLimit_ShouldReturnPartialStatusAndRemainingDebt()
        {
            // Arrange:
            // فاتورة 10,000، دفع 4,000 -> المتبقي 6,000
            // NetBalance = 20,000 (شاملاً 10,000) -> السابق 10,000 + المتبقي 6,000 = 16,000 <= السقف 20,000
            var customer = CreateCustomer(isActive: true, creditLimit: 20_000m, netBalance: 20_000m);
            _customerRepoMock.Setup(r => r.GetCustomerDetailsWithBalanceAsync(10)).ReturnsAsync(customer);

            var payments = new List<CreateOrderPaymentCommand> { CreateCashPayment(4_000m) };

            // Act
            var result = await _sut.ProcessPaymentsAsync(63, 10_000m, payments, 7, 3, customerId: 10, "", new());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
            result.Data.TotalPaidYER.Should().Be(4_000m);
            result.Data.ReturnedChangeYER.Should().Be(0m);
            result.Data.RemainingDebtYER.Should().Be(6_000m);
        }

        #endregion

        #region Helpers & Builders (دوال مساعدة لتقليل التكرار)

        private void SetupDefaultPaymentMethods()
        {
            var methods = new Dictionary<int, PaymentMethodCacheItem>
            {
                [PaymentMethodConsts.Cash] = new(RequiresReference: false, MethodName: "كاش"),
                [PaymentMethodConsts.BankTransfer] = new(RequiresReference: true, MethodName: "تحويل بنكي"),
                [PaymentMethodConsts.CreditCard] = new(RequiresReference: true, MethodName: "بطاقة شبكة")
            };

            _paymentMethodCacheMock
                .Setup(c => c.GetActivePaymentMethodsAsync())
                .ReturnsAsync(methods);
        }

        private void SetupDrawerBalance(decimal balanceYER)
        {
            _financialAccountRepoMock
                .Setup(r => r.GetPeriodCashDrawerBalanceAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(balanceYER);
        }

        // دالة احترافية لمحاكاة GetAsync عندما يستخدم الكود الأصلي Anonymous Type في الـ selector
        private void SetupFinancialAccounts(params FinancialAccount[] accounts)
        {
            _financialAccountRepoMock
                .Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<FinancialAccount, bool>>>(),
                    It.IsAny<Expression<Func<FinancialAccount, It.IsAnyType>>>()))
                .Returns(new InvocationFunc(invocation =>
                {
                    var predicate = ((Expression<Func<FinancialAccount, bool>>)invocation.Arguments[0]).Compile();
                    var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();

                    var matchedAccount = accounts.FirstOrDefault(predicate);
                    var resultType = invocation.Method.GetGenericArguments()[0];
                    object? resultValue = matchedAccount is null ? null : selector.DynamicInvoke(matchedAccount);

                    var fromResult = typeof(Task)
                        .GetMethod(nameof(Task.FromResult))!
                        .MakeGenericMethod(resultType);

                    return fromResult.Invoke(null, new[] { resultValue })!;
                }));
        }

        private List<PaymentBatch> CaptureAddedBatches()
        {
            var list = new List<PaymentBatch>();
            _batchRepoMock
                .Setup(r => r.AddAsync(It.IsAny<PaymentBatch>()))
                .Callback<PaymentBatch>(b => list.Add(b))
                .ReturnsAsync((PaymentBatch b) => b);
            return list;
        }

        private List<CashTransaction> CaptureAddedCashTransactions()
        {
            var list = new List<CashTransaction>();
            _cashTransRepoMock
                .Setup(r => r.AddAsync(It.IsAny<CashTransaction>()))
                .Callback<CashTransaction>(t => list.Add(t))
                .ReturnsAsync((CashTransaction t) => t);
            return list;
        }

        private List<PaymentAllocation> CaptureAddedAllocations()
        {
            var list = new List<PaymentAllocation>();
            _allocationRepoMock
                .Setup(r => r.AddAsync(It.IsAny<PaymentAllocation>()))
                .Callback<PaymentAllocation>(a => list.Add(a))
                .ReturnsAsync((PaymentAllocation a) => a);
            return list;
        }

        private static CreateOrderPaymentCommand CreateCashPayment(decimal amount) =>
            new(
                MethodId: PaymentMethodConsts.Cash,
                AccountId: SystemAccountConsts.MainCashAccountId,
                CurrencyId: CurrencyConsts.YER,
                Amount: amount,
                ReferenceNumber: null,
                Notes: null);

        private CustomerDetailsDto CreateCustomer(bool isActive, decimal creditLimit, decimal netBalance) =>
            new(
                CustomerId: 10,
                Name: "عميل تجريبي",
                Phone: "777000111",
                IsActive: isActive,
                CreditLimit: creditLimit,
                OpeningBalance: 0m,
                RemainingOpeningBalance: 0m,
                TotalCreditSales: netBalance,
                TotalPayments: 0m,
                NetBalance: netBalance,
                CreatedAt: _fixedNow,
                CreatedBy: 1,
                LastModified: _fixedNow,
                UserModified: 1,
                DeactivatedByUserId: null,
                DeactivatedDate: null);

        #endregion
    }
}
