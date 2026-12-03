using Learniverse.Application.Features.Payments.Commands.StartPayment;

namespace Learniverse.UnitTests;

public sealed class StartPaymentCommandValidatorTests
{
    private readonly StartPaymentCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenCourseIdAndPhoneAreValid_ReturnsNoErrors()
    {
        var command = new StartPaymentCommand(
            Guid.NewGuid(),
            "0123456789");

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_WhenCourseIdIsEmpty_ReturnsCourseIdError()
    {
        var command = new StartPaymentCommand(Guid.Empty, "0123456789");

        var result = _validator.Validate(command);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(StartPaymentCommand.CourseId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenPhoneNumberIsMissing_ReturnsPhoneNumberError(
        string? phoneNumber)
    {
        var command = new StartPaymentCommand(Guid.NewGuid(), phoneNumber!);

        var result = _validator.Validate(command);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(StartPaymentCommand.PhoneNumber));
    }

    [Fact]
    public void Validate_WhenPhoneNumberExceeds32Characters_ReturnsPhoneNumberError()
    {
        var command = new StartPaymentCommand(
            Guid.NewGuid(),
            new string('1', 33));

        var result = _validator.Validate(command);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(StartPaymentCommand.PhoneNumber));
    }
}
