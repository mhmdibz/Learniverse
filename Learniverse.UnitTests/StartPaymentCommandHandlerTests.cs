using Learniverse.Application.Features.Payments.Commands.StartPayment;
using Learniverse.Application.Exceptions;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Identity;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Moq;

namespace Learniverse.UnitTests;

public sealed class StartPaymentCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenPaymentStartsSuccessfully_CreatesPaymentAndReturnsCheckoutUrl()
    {
        const string studentId = "student-1";
        const string phoneNumber = "0123456789";
        const string fullName = "Ada Lovelace Byron";
        const string externalReference = "payment-reference-1";
        const string checkoutUrl = "https://paymob.example/checkout/1";
        var cancellationToken = CancellationToken.None;

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();
        var courseId = course.Id;

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetPublishedByIdAsync(
                courseId,
                cancellationToken))
            .ReturnsAsync(course);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.HasAccessAsync(
                studentId,
                course.Id,
                cancellationToken))
            .ReturnsAsync(false);

        Payment? addedPayment = null;
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.ExpirePendingForStudentAndCourseAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(0);
        paymentRepository
            .Setup(repository => repository.GetActivePendingAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync((Payment?)null);
        paymentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Payment>(),
                cancellationToken))
            .Callback<Payment, CancellationToken>(
                (payment, _) => addedPayment = payment)
            .Returns(Task.CompletedTask);

        StartPaymentRequest? gatewayRequest = null;
        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.StartPaymentAsync(
                It.IsAny<StartPaymentRequest>(),
                cancellationToken))
            .Callback<StartPaymentRequest, CancellationToken>(
                (request, _) => gatewayRequest = request)
            .ReturnsAsync(new PaymentSessionResult(
                PaymentSessionStatus.Accepted,
                checkoutUrl,
                externalReference));

        var currentUserService = new Mock<ICurrentUserService>(MockBehavior.Strict);
        currentUserService
            .SetupGet(service => service.UserId)
            .Returns(studentId);

        var identityService = new Mock<IIdentityService>(MockBehavior.Strict);
        identityService
            .Setup(service => service.GetFullNameAsync(studentId))
            .ReturnsAsync(fullName);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.Serializable))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(cancellationToken))
            .ReturnsAsync(1);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var handler = new StartPaymentCommandHandler(
            courseRepository.Object,
            enrollmentRepository.Object,
            paymentRepository.Object,
            paymentGateway.Object,
            currentUserService.Object,
            identityService.Object,
            unitOfWork.Object);

        var result = await handler.Handle(
            new StartPaymentCommand(courseId, $" {phoneNumber} "),
            cancellationToken);

        var persistedPayment = Assert.IsType<Payment>(addedPayment);
        var actualGatewayRequest = Assert.IsType<StartPaymentRequest>(gatewayRequest);

        Assert.Equal(checkoutUrl, result.CheckoutUrl);
        Assert.Equal(persistedPayment.Id, result.PaymentId);
        Assert.Equal(studentId, persistedPayment.StudentId);
        Assert.Equal(course.Id, persistedPayment.CourseId);
        Assert.Equal(100m, persistedPayment.Amount);
        Assert.Equal(PaymentStatus.Pending, persistedPayment.Status);
        Assert.Equal(externalReference, persistedPayment.ExternalReference);
        Assert.Equal(persistedPayment.Id, actualGatewayRequest.PaymentId);
        Assert.Equal(10_000L, actualGatewayRequest.AmountInMinorUnits);
        Assert.Equal("EGP", actualGatewayRequest.Currency);
        Assert.Equal(course.Title, actualGatewayRequest.ItemName);
        Assert.Equal("Ada", actualGatewayRequest.Customer.FirstName);
        Assert.Equal("Lovelace Byron", actualGatewayRequest.Customer.LastName);
        Assert.Equal(phoneNumber, actualGatewayRequest.Customer.PhoneNumber);

        paymentRepository.Verify(repository => repository.AddAsync(
            It.IsAny<Payment>(),
            cancellationToken), Times.Once);
        paymentRepository.Verify(repository => repository.ExpirePendingForStudentAndCourseAsync(
            studentId,
            courseId,
            It.IsAny<DateTime>(),
            cancellationToken), Times.Once);
        paymentRepository.Verify(repository => repository.GetActivePendingAsync(
            studentId,
            courseId,
            It.IsAny<DateTime>(),
            cancellationToken), Times.Once);
        paymentGateway.Verify(gateway => gateway.StartPaymentAsync(
            It.IsAny<StartPaymentRequest>(),
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.Serializable), Times.Once);
        unitOfWork.Verify(work => work.SaveChangesAsync(cancellationToken), Times.Exactly(2));
        unitOfWork.Verify(work => work.CommitTransactionAsync(cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenActivePaymentExists_RejectsWithoutAddingPaymentOrCallingGateway()
    {
        const string studentId = "student-1";
        const string fullName = "Ada Lovelace";
        const string phoneNumber = "0123456789";
        var cancellationToken = CancellationToken.None;

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();

        var activePayment = Payment.Create(
            studentId,
            course.Id,
            course.Price,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetPublishedByIdAsync(
                course.Id,
                cancellationToken))
            .ReturnsAsync(course);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.HasAccessAsync(
                studentId,
                course.Id,
                cancellationToken))
            .ReturnsAsync(false);

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.ExpirePendingForStudentAndCourseAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(0);
        paymentRepository
            .Setup(repository => repository.GetActivePendingAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(activePayment);

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        var currentUserService = new Mock<ICurrentUserService>(MockBehavior.Strict);
        currentUserService
            .SetupGet(service => service.UserId)
            .Returns(studentId);

        var identityService = new Mock<IIdentityService>(MockBehavior.Strict);
        identityService
            .Setup(service => service.GetFullNameAsync(studentId))
            .ReturnsAsync(fullName);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.Serializable))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var handler = new StartPaymentCommandHandler(
            courseRepository.Object,
            enrollmentRepository.Object,
            paymentRepository.Object,
            paymentGateway.Object,
            currentUserService.Object,
            identityService.Object,
            unitOfWork.Object);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(
                new StartPaymentCommand(course.Id, phoneNumber),
                cancellationToken));

        Assert.Contains("active payment attempt already exists", exception.Message);
        paymentRepository.Verify(repository => repository.AddAsync(
            It.IsAny<Payment>(),
            cancellationToken), Times.Never);
        paymentGateway.VerifyNoOtherCalls();
        unitOfWork.Verify(work => work.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.Serializable), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenStudentAlreadyHasCourseAccess_RejectsBeforeCreatingPayment()
    {
        const string studentId = "student-1";
        var cancellationToken = CancellationToken.None;

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetPublishedByIdAsync(
                course.Id,
                cancellationToken))
            .ReturnsAsync(course);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.HasAccessAsync(
                studentId,
                course.Id,
                cancellationToken))
            .ReturnsAsync(true);

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        var currentUserService = new Mock<ICurrentUserService>(MockBehavior.Strict);
        currentUserService
            .SetupGet(service => service.UserId)
            .Returns(studentId);
        var identityService = new Mock<IIdentityService>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var handler = new StartPaymentCommandHandler(
            courseRepository.Object,
            enrollmentRepository.Object,
            paymentRepository.Object,
            paymentGateway.Object,
            currentUserService.Object,
            identityService.Object,
            unitOfWork.Object);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(
                new StartPaymentCommand(course.Id, "0123456789"),
                cancellationToken));

        Assert.Contains("already enrolled", exception.Message);
        paymentRepository.VerifyNoOtherCalls();
        paymentGateway.VerifyNoOtherCalls();
        identityService.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null, "A full name is required")]
    [InlineData("", "A full name is required")]
    [InlineData("   ", "A full name is required")]
    [InlineData("Ada", "A first and last name are required")]
    public async Task Handle_WhenStudentNameIsInvalid_RejectsBeforeStartingPayment(
        string? fullName,
        string expectedMessage)
    {
        var fixture = CreateFixture(
            fullName,
            new PaymentSessionResult(
                PaymentSessionStatus.Accepted,
                "https://paymob.example/checkout/1",
                "payment-reference-1"));

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => fixture.Handler.Handle(
                new StartPaymentCommand(fixture.Course.Id, "0123456789"),
                CancellationToken.None));

        Assert.Contains(expectedMessage, exception.Message);
        fixture.IdentityService.Verify(service => service.GetFullNameAsync("student-1"), Times.Once);
        fixture.PaymentRepository.VerifyNoOtherCalls();
        fixture.PaymentGateway.VerifyNoOtherCalls();
        fixture.UnitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenPaymentProviderRejectsRequest_MarksPaymentFailedAndThrows()
    {
        var fixture = CreateFixture(
            "Ada Lovelace",
            new PaymentSessionResult(PaymentSessionStatus.Rejected, null, null));

        await Assert.ThrowsAsync<PaymentProviderRejectedException>(
            () => fixture.Handler.Handle(
                new StartPaymentCommand(fixture.Course.Id, "0123456789"),
                CancellationToken.None));

        var payment = Assert.IsType<Payment>(fixture.GetAddedPayment());
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Null(payment.ExternalReference);
        fixture.PaymentGateway.Verify(gateway => gateway.StartPaymentAsync(
            It.IsAny<StartPaymentRequest>(),
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Exactly(2));
        fixture.UnitOfWork.Verify(work => work.CommitTransactionAsync(
            CancellationToken.None), Times.Once);
    }

    [Theory]
    [InlineData(PaymentSessionStatus.Unknown, null, null)]
    [InlineData(PaymentSessionStatus.Accepted, null, "payment-reference-1")]
    [InlineData(PaymentSessionStatus.Accepted, "https://paymob.example/checkout/1", null)]
    [InlineData(PaymentSessionStatus.Accepted, " ", "payment-reference-1")]
    public async Task Handle_WhenProviderOutcomeIsUnknownOrIncomplete_KeepsPaymentPendingAndThrows(
        PaymentSessionStatus status,
        string? checkoutUrl,
        string? externalReference)
    {
        var fixture = CreateFixture(
            "Ada Lovelace",
            new PaymentSessionResult(status, checkoutUrl, externalReference));

        await Assert.ThrowsAsync<PaymentOutcomeUnknownException>(
            () => fixture.Handler.Handle(
                new StartPaymentCommand(fixture.Course.Id, "0123456789"),
                CancellationToken.None));

        var payment = Assert.IsType<Payment>(fixture.GetAddedPayment());
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Null(payment.ExternalReference);
        fixture.PaymentGateway.Verify(gateway => gateway.StartPaymentAsync(
            It.IsAny<StartPaymentRequest>(),
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.CommitTransactionAsync(
            CancellationToken.None), Times.Once);
    }

    private static PaymentStartFixture CreateFixture(
        string? fullName,
        PaymentSessionResult providerResult)
    {
        const string studentId = "student-1";
        var cancellationToken = CancellationToken.None;

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetPublishedByIdAsync(
                course.Id,
                cancellationToken))
            .ReturnsAsync(course);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.HasAccessAsync(
                studentId,
                course.Id,
                cancellationToken))
            .ReturnsAsync(false);

        Payment? addedPayment = null;
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.ExpirePendingForStudentAndCourseAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(0);
        paymentRepository
            .Setup(repository => repository.GetActivePendingAsync(
                studentId,
                course.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync((Payment?)null);
        paymentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Payment>(),
                cancellationToken))
            .Callback<Payment, CancellationToken>(
                (payment, _) => addedPayment = payment)
            .Returns(Task.CompletedTask);

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.StartPaymentAsync(
                It.IsAny<StartPaymentRequest>(),
                cancellationToken))
            .ReturnsAsync(providerResult);

        var currentUserService = new Mock<ICurrentUserService>(MockBehavior.Strict);
        currentUserService
            .SetupGet(service => service.UserId)
            .Returns(studentId);

        var identityService = new Mock<IIdentityService>(MockBehavior.Strict);
        identityService
            .Setup(service => service.GetFullNameAsync(studentId))
            .ReturnsAsync(fullName);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.Serializable))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(cancellationToken))
            .ReturnsAsync(1);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var handler = new StartPaymentCommandHandler(
            courseRepository.Object,
            enrollmentRepository.Object,
            paymentRepository.Object,
            paymentGateway.Object,
            currentUserService.Object,
            identityService.Object,
            unitOfWork.Object);

        return new PaymentStartFixture(
            course,
            handler,
            identityService,
            paymentRepository,
            paymentGateway,
            unitOfWork,
            () => addedPayment);
    }

    private sealed record PaymentStartFixture(
        Course Course,
        StartPaymentCommandHandler Handler,
        Mock<IIdentityService> IdentityService,
        Mock<IPaymentRepository> PaymentRepository,
        Mock<IPaymentGateway> PaymentGateway,
        Mock<IUnitOfWork> UnitOfWork,
        Func<Payment?> GetAddedPayment);
}
