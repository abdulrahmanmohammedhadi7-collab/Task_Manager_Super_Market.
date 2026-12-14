using System.Linq.Expressions;
using Application.Features.Syttings.Commands.UpdateSettings;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Settings;

public class UpdateSettingsValidatorTests
{
    private readonly UpdateSettingsValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال قائمة إعدادات صالحة ومفاتيح غير مكررة
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new UpdateSettingsCommand(new[]
        {
            new SettingUpdateItemCommand(SettingKeys.EnableRounding100, "true", "تفعيل الجبر"),
            new SettingUpdateItemCommand(SettingKeys.MaxReturnDays, "7")
        });

        _validator.Validate(cmd).IsValid.Should().BeTrue();
    }

    // يفحص رفض القائمة الفارغة، تكرار المفتاح (حتى مع اختلاف حالة الأحرف)، أو القيمة الفارغة/المسافات
    [Fact]
    public void Validate_WhenEmptyDuplicateKeyOrBlankValue_ShouldFail()
    {
        _validator.Validate(new UpdateSettingsCommand(Array.Empty<SettingUpdateItemCommand>())).IsValid.Should().BeFalse();

        var dupCmd = new UpdateSettingsCommand(new[]
        {
            new SettingUpdateItemCommand("max_return_days", "7"),
            new SettingUpdateItemCommand(" MAX_RETURN_DAYS ", "14")
        });
        _validator.Validate(dupCmd).IsValid.Should().BeFalse();

        var blankValCmd = new UpdateSettingsCommand(new[]
        {
            new SettingUpdateItemCommand(SettingKeys.MaxReturnDays, "   ")
        });
        _validator.Validate(blankValCmd).IsValid.Should().BeFalse();
    }
}

public class UpdateSettingsCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Setting>> _settingRepoMock;
    private readonly Mock<ISettingsCacheService> _cacheMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly UpdateSettingsCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 30, 12, 30, 0);

    public UpdateSettingsCommandHandlerTests()
    {
        _settingRepoMock = new Mock<IGenericRepository<Setting>>();
        _cacheMock = new Mock<ISettingsCacheService>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _userMock.Setup(u => u.UserId).Returns(7);
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);

        _sut = new UpdateSettingsCommandHandler(
            _settingRepoMock.Object, _cacheMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 وعدم الحفظ أو مسح الكاش إذا كان أحد مفاتيح الإعدادات غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenSettingKeyNotFound_ShouldReturn404WithoutSavingOrClearingCache()
    {
        _settingRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<Setting, bool>>>()))
            .ReturnsAsync(new List<Setting>());

        var cmd = new UpdateSettingsCommand(new[] { new SettingUpdateItemCommand("UNKNOWN_KEY", "10") });
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _settingRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص رفض القيم المخالفة لنوع البيانات (Int سالب أو نص، Decimal سالب أو نص، Boolean غير true/false) برمز 400
    [Theory]
    [InlineData(SettingKeys.MaxReturnDays, SettingDataTypes.Int, "-5")]
    [InlineData(SettingKeys.MaxReturnDays, SettingDataTypes.Int, "abc")]
    [InlineData(SettingKeys.DefaultMinStock, SettingDataTypes.Decimal, "-1.5")]
    [InlineData(SettingKeys.DefaultMinStock, SettingDataTypes.Decimal, "xyz")]
    [InlineData(SettingKeys.EnableRounding100, SettingDataTypes.Boolean, "yes")]
    public async Task Handle_WhenValueViolatesDataType_ShouldReturn400WithoutSavingOrClearingCache(
        string key, string dataType, string invalidValue)
    {
        _settingRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<Setting, bool>>>()))
            .ReturnsAsync(new List<Setting>
            {
                new() { SettingKey = key, DataType = dataType, SettingValue = "1", IsActive = true }
            });

        var cmd = new UpdateSettingsCommand(new[] { new SettingUpdateItemCommand(key, invalidValue) });
        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _settingRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص تحديث عدة إعدادات دفعة واحدة، وتوحيد قيمة Boolean إلى lowercase، والحفاظ على الوصف القديم عند null، ومسح الكاش فوراً
    [Fact]
    public async Task Handle_WhenValidMultipleSettings_ShouldNormalizeBooleanPreserveNullDescriptionSaveAndClearCache()
    {
        var sBool = new Setting { SettingKey = SettingKeys.EnableRounding100, DataType = SettingDataTypes.Boolean, SettingValue = "false", Description = "وصف قديم", IsActive = true };
        var sInt = new Setting { SettingKey = SettingKeys.MaxReturnDays, DataType = SettingDataTypes.Int, SettingValue = "7", Description = "قديم", IsActive = true };
        var sStr = new Setting { SettingKey = SettingKeys.StoreName, DataType = SettingDataTypes.String, SettingValue = "سوبرماركت", Description = "الاسم", IsActive = true };

        _settingRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<Setting, bool>>>()))
            .ReturnsAsync(new List<Setting> { sBool, sInt, sStr });

        var cmd = new UpdateSettingsCommand(new[]
        {
            new SettingUpdateItemCommand("enable_rounding_100", " TRUE ", Description: null), // لا يغير الوصف القديم، ويوحّد إلى "true"
            new SettingUpdateItemCommand(SettingKeys.MaxReturnDays, "14", Description: "  أسبوعان  "),
            new SettingUpdateItemCommand(SettingKeys.StoreName, "  سوبرماركت اليمن  ", Description: "   ") // مسافات تصفّر الوصف
        });

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        sBool.SettingValue.Should().Be("true");
        sBool.Description.Should().Be("وصف قديم"); // لم يتغير
        sBool.LastModified.Should().Be(_fixedNow);
        sBool.UserModified.Should().Be(7);

        sInt.SettingValue.Should().Be("14");
        sInt.Description.Should().Be("أسبوعان");

        sStr.SettingValue.Should().Be("سوبرماركت اليمن");
        sStr.Description.Should().BeNull();

        _settingRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}