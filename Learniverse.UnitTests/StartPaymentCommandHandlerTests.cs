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
}
