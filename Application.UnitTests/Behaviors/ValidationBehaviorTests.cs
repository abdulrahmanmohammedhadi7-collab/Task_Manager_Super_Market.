using Application.Behaviors;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Moq;

namespace Application.UnitTests.Behaviors;

public class ValidationBehaviorTests
{
    public sealed record DummyRequest(string Name) : IRequest<string>;

    // يفحص تمرير الطلب مباشرة إلى الهاندلر التالي (next) عند عدم وجود أي Validators مسجلة للطلب
    [Fact]
    public async Task Handle_WhenNoValidatorsRegistered_ShouldCallNextAndReturnResponse()
    {
        // Arrange
        var behavior = new ValidationBehavior<DummyRequest, string>(Enumerable.Empty<IValidator<DummyRequest>>());
        bool nextCalled = false;

        // Act (ملاحظة: لو كنت على MediatR 12.5+ غيّر () إلى _ =>)
        var response = await behavior.Handle(
               new DummyRequest("Test"),
         _ =>
         {
            nextCalled = true;
            return Task.FromResult("Success");
         },
     CancellationToken.None);

        // Assert
        nextCalled.Should().BeTrue();
        response.Should().Be("Success");
    }

    // يفحص تمرير الطلب إلى الهاندلر التالي عندما تنجح جميع الـ Validators دون أي أخطاء
    [Fact]
    public async Task Handle_WhenAllValidatorsPass_ShouldCallNextAndReturnResponse()
    {
        // Arrange
        var validatorMock = new Mock<IValidator<DummyRequest>>();
        validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<DummyRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        var behavior = new ValidationBehavior<DummyRequest, string>(new[] { validatorMock.Object });

        // Act
        var response = await behavior.Handle(
            new DummyRequest("Valid"),
            _ => Task.FromResult("OK"),
            CancellationToken.None);
        // Assert
        response.Should().Be("OK");
    }

    // يفحص رمي ValidationException وتجميع كل الأخطاء وعدم استدعاء الهاندلر التالي عند فشل التحقق
    [Fact]
    public async Task Handle_WhenValidationFails_ShouldThrowValidationExceptionAndNotCallNext()
    {
        // Arrange
        var validatorMock = new Mock<IValidator<DummyRequest>>();
        validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<DummyRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult(new[]
            {
                new ValidationFailure("Name", "الاسم مطلوب")
            }));

        var behavior = new ValidationBehavior<DummyRequest, string>(new[] { validatorMock.Object });
        bool nextCalled = false;

        // Act
        var act = () => behavior.Handle(
            new DummyRequest(""),
     _    =>
        {
           nextCalled = true;
           return Task.FromResult("ShouldNotReach");
        },
     CancellationToken.None);
        // Assert
        var ex = await act.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().ContainSingle(e => e.PropertyName == "Name" && e.ErrorMessage == "الاسم مطلوب");
        nextCalled.Should().BeFalse();
    }
}