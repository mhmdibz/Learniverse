using Learniverse.Application.Features.Payments.Commands.ProcessPaymentNotification;
using Learniverse.Application.Exceptions;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Domain.Enums;
using Microsoft.Extensions.Logging;
using Moq;

namespace Learniverse.UnitTests;

public sealed class ProcessPaymentNotificationCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenNotificationIsUnverified_RejectsWithoutAccessingRepositoriesOrUnitOfWork()
    {
        const string rawBody = "{\"event\":\"payment.success\"}";
        const string signature = "invalid-signature";
        var cancellationToken = CancellationToken.None;

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                cancellationToken))
            .ReturnsAsync(new PaymentNotificationResult(
                IsVerified: false,
                PaymentReference: null,
                AmountInMinorUnits: null,
                Currency: null,
                ProviderTransactionId: null,
                Status: PaymentNotificationStatus.Unrecognized));

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        var logger = new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>();

        var handler = new ProcessPaymentNotificationCommandHandler(
            paymentGateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            logger.Object);

        var result = await handler.Handle(
            new ProcessPaymentNotificationCommand(rawBody, signature),
            cancellationToken);

        Assert.False(result.Acknowledged);
        Assert.False(result.Retryable);

        paymentGateway.Verify(gateway => gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest(rawBody, signature),
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenVerifiedPaymentSucceeds_CreatesEnrollmentAndCompletesProvisioning()
    {
        const string rawBody = "{\"event\":\"payment.success\"}";
        const string signature = "valid-signature";
        const string externalReference = "payment-reference-1";
        const string providerTransactionId = "provider-transaction-1";
        var cancellationToken = CancellationToken.None;
        var courseId = Guid.NewGuid();

        var payment = Payment.Create(
            "student-1",
            courseId,
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                cancellationToken))
            .ReturnsAsync(new PaymentNotificationResult(
                IsVerified: true,
                PaymentReference: externalReference,
                AmountInMinorUnits: 10_000,
                Currency: "EGP",
                ProviderTransactionId: providerTransactionId,
                Status: PaymentNotificationStatus.Succeeded));

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.GetByStudentAndCourseAsync(
                "student-1",
                courseId,
                cancellationToken))
            .ReturnsAsync((Enrollment?)null);
        Enrollment? createdEnrollment = null;
        enrollmentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Enrollment>(),
                cancellationToken))
            .Callback<Enrollment, CancellationToken>(
                (enrollment, _) => createdEnrollment = enrollment)
            .Returns(Task.CompletedTask);

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetByIdAsync(
                courseId,
                cancellationToken))
            .ReturnsAsync(course);

        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SavePaymentNotificationChangesAsync(
                cancellationToken))
            .ReturnsAsync(1);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var logger = new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>();
        var handler = new ProcessPaymentNotificationCommandHandler(
            paymentGateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            logger.Object);

        var result = await handler.Handle(
            new ProcessPaymentNotificationCommand(rawBody, signature),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(
            EnrollmentProvisioningStatus.Completed,
            payment.EnrollmentProvisioningStatus);
        Assert.NotNull(createdEnrollment);
        Assert.Equal("student-1", createdEnrollment.StudentId);
        Assert.Equal(courseId, createdEnrollment.CourseId);
        Assert.Equal(EnrollmentStatus.Active, createdEnrollment.Status);

        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        courseRepository.Verify(repository => repository.GetByIdAsync(
            courseId,
            cancellationToken), Times.Once);
        enrollmentRepository.Verify(repository => repository.GetByStudentAndCourseAsync(
            "student-1",
            courseId,
            cancellationToken), Times.Once);
        enrollmentRepository.Verify(repository => repository.AddAsync(
            It.Is<Enrollment>(enrollment =>
                enrollment.StudentId == "student-1" &&
                enrollment.CourseId == courseId),
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        unitOfWork.Verify(work => work.SavePaymentNotificationChangesAsync(
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenSuccessfulNotificationWasAlreadyProvisioned_AcknowledgesWithoutProvisioningAgain()
    {
        const string rawBody = "{\"event\":\"payment.success\"}";
        const string signature = "valid-signature";
        const string externalReference = "payment-reference-1";
        const string providerTransactionId = "provider-transaction-1";
        var cancellationToken = CancellationToken.None;
        var courseId = Guid.NewGuid();

        var payment = Payment.Create(
            "student-1",
            courseId,
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);
        payment.MarkAsPaid(providerTransactionId);
        payment.MarkEnrollmentProvisioningCompleted();
        var paidAtUtc = payment.PaidAtUtc;

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                cancellationToken))
            .ReturnsAsync(new PaymentNotificationResult(
                IsVerified: true,
                PaymentReference: externalReference,
                AmountInMinorUnits: 10_000,
                Currency: "EGP",
                ProviderTransactionId: providerTransactionId,
                Status: PaymentNotificationStatus.Succeeded));

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        var logger = new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>();
        var handler = new ProcessPaymentNotificationCommandHandler(
            paymentGateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            logger.Object);

        var result = await handler.Handle(
            new ProcessPaymentNotificationCommand(rawBody, signature),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(providerTransactionId, payment.ProviderTransactionId);
        Assert.Equal(paidAtUtc, payment.PaidAtUtc);
        Assert.Equal(
            EnrollmentProvisioningStatus.Completed,
            payment.EnrollmentProvisioningStatus);

        paymentGateway.Verify(gateway => gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest(rawBody, signature),
            cancellationToken), Times.Once);
        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(9_999L, "EGP")]
    [InlineData(10_000L, "USD")]
    public async Task Handle_WhenVerifiedNotificationAmountOrCurrencyDoesNotMatch_AcknowledgesWithoutUpdatingPayment(
        long amountInMinorUnits,
        string currency)
    {
        const string rawBody = "{\"event\":\"payment.success\"}";
        const string signature = "valid-signature";
        const string externalReference = "payment-reference-1";
        var cancellationToken = CancellationToken.None;
        var courseId = Guid.NewGuid();

        var payment = Payment.Create(
            "student-1",
            courseId,
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                cancellationToken))
            .ReturnsAsync(new PaymentNotificationResult(
                IsVerified: true,
                PaymentReference: externalReference,
                AmountInMinorUnits: amountInMinorUnits,
                Currency: currency,
                ProviderTransactionId: "provider-transaction-1",
                Status: PaymentNotificationStatus.Succeeded));

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        var logger = new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>();
        var handler = new ProcessPaymentNotificationCommandHandler(
            paymentGateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            logger.Object);

        var result = await handler.Handle(
            new ProcessPaymentNotificationCommand(rawBody, signature),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Null(payment.ProviderTransactionId);
        Assert.Equal(
            EnrollmentProvisioningStatus.NotStarted,
            payment.EnrollmentProvisioningStatus);

        paymentGateway.Verify(gateway => gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest(rawBody, signature),
            cancellationToken), Times.Once);
        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenPersistenceConflictOccurs_RollsBackAndReturnsRetryableResponse()
    {
        const string rawBody = "{\"event\":\"payment.success\"}";
        const string signature = "valid-signature";
        const string externalReference = "payment-reference-1";
        const string providerTransactionId = "provider-transaction-1";
        var cancellationToken = CancellationToken.None;
        var courseId = Guid.NewGuid();

        var payment = Payment.Create(
            "student-1",
            courseId,
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);

        var course = Course.Create(
            "Paid course",
            "Course description",
            100m,
            "instructor-1",
            Guid.NewGuid());
        course.AddSection("Section 1", "Section description", 1);
        course.Publish();

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                cancellationToken))
            .ReturnsAsync(new PaymentNotificationResult(
                IsVerified: true,
                PaymentReference: externalReference,
                AmountInMinorUnits: 10_000,
                Currency: "EGP",
                ProviderTransactionId: providerTransactionId,
                Status: PaymentNotificationStatus.Succeeded));

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        enrollmentRepository
            .Setup(repository => repository.GetByStudentAndCourseAsync(
                "student-1",
                courseId,
                cancellationToken))
            .ReturnsAsync((Enrollment?)null);
        enrollmentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Enrollment>(),
                cancellationToken))
            .Returns(Task.CompletedTask);

        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        courseRepository
            .Setup(repository => repository.GetByIdAsync(
                courseId,
                cancellationToken))
            .ReturnsAsync(course);

        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SavePaymentNotificationChangesAsync(
                cancellationToken))
            .ThrowsAsync(new RetryablePersistenceConflictException(
                new InvalidOperationException("Concurrency conflict.")));
        unitOfWork
            .Setup(work => work.RollbackTransactionAsync(CancellationToken.None))
            .Returns(Task.CompletedTask);

        var logger = new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>();
        var handler = new ProcessPaymentNotificationCommandHandler(
            paymentGateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            logger.Object);

        var result = await handler.Handle(
            new ProcessPaymentNotificationCommand(rawBody, signature),
            cancellationToken);

        Assert.False(result.Acknowledged);
        Assert.True(result.Retryable);

        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        unitOfWork.Verify(work => work.SavePaymentNotificationChangesAsync(
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            CancellationToken.None), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenVerifiedPaymentFails_MarksPendingPaymentFailed()
    {
        const string externalReference = "payment-reference-1";
        var cancellationToken = CancellationToken.None;
        var payment = Payment.Create(
            "student-1",
            Guid.NewGuid(),
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);
        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SavePaymentNotificationChangesAsync(cancellationToken))
            .ReturnsAsync(1);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var notification = new PaymentNotificationResult(
            IsVerified: true,
            PaymentReference: externalReference,
            AmountInMinorUnits: 10_000,
            Currency: "EGP",
            ProviderTransactionId: "provider-transaction-1",
            Status: PaymentNotificationStatus.Failed);
        var (handler, gateway) = CreateHandlerForNotification(
            notification,
            paymentRepository,
            enrollmentRepository,
            courseRepository,
            unitOfWork);

        var result = await handler.Handle(
            CreateNotificationCommand(),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        Assert.Equal(PaymentStatus.Failed, payment.Status);

        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        unitOfWork.Verify(work => work.SavePaymentNotificationChangesAsync(
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        gateway.Verify(gateway => gateway.VerifyNotificationAsync(
            It.IsAny<PaymentNotificationRequest>(),
            cancellationToken), Times.Once);
    }

    [Theory]
    [InlineData(PaymentNotificationStatus.Pending)]
    [InlineData(PaymentNotificationStatus.Unrecognized)]
    public async Task Handle_WhenNotificationIsPendingOrUnrecognized_AcknowledgesWithoutUpdatingPayment(
        PaymentNotificationStatus status)
    {
        const string externalReference = "payment-reference-1";
        var cancellationToken = CancellationToken.None;
        var payment = Payment.Create(
            "student-1",
            Guid.NewGuid(),
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);
        var notification = new PaymentNotificationResult(
            IsVerified: true,
            PaymentReference: externalReference,
            AmountInMinorUnits: 10_000,
            Currency: "EGP",
            ProviderTransactionId: "provider-transaction-1",
            Status: status);

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync(payment);
        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        var (handler, gateway) = CreateHandlerForNotification(
            notification,
            paymentRepository,
            enrollmentRepository,
            courseRepository,
            unitOfWork);

        var result = await handler.Handle(
            CreateNotificationCommand(),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Null(payment.ProviderTransactionId);
        Assert.Equal(
            EnrollmentProvisioningStatus.NotStarted,
            payment.EnrollmentProvisioningStatus);

        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
        gateway.Verify(gateway => gateway.VerifyNotificationAsync(
            It.IsAny<PaymentNotificationRequest>(),
            cancellationToken), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenVerifiedNotificationHasUnknownPaymentReference_AcknowledgesWithoutOpeningTransaction()
    {
        const string externalReference = "unknown-payment-reference";
        var cancellationToken = CancellationToken.None;
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByExternalReferenceAsync(
                externalReference,
                cancellationToken))
            .ReturnsAsync((Payment?)null);
        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        var courseRepository = new Mock<ICourseRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IPaymentNotificationUnitOfWork>(MockBehavior.Strict);
        var notification = new PaymentNotificationResult(
            IsVerified: true,
            PaymentReference: externalReference,
            AmountInMinorUnits: 10_000,
            Currency: "EGP",
            ProviderTransactionId: "provider-transaction-1",
            Status: PaymentNotificationStatus.Succeeded);
        var (handler, gateway) = CreateHandlerForNotification(
            notification,
            paymentRepository,
            enrollmentRepository,
            courseRepository,
            unitOfWork);

        var result = await handler.Handle(
            CreateNotificationCommand(),
            cancellationToken);

        Assert.True(result.Acknowledged);
        Assert.False(result.Retryable);
        paymentRepository.Verify(repository => repository.GetByExternalReferenceAsync(
            externalReference,
            cancellationToken), Times.Once);
        paymentRepository.VerifyNoOtherCalls();
        enrollmentRepository.VerifyNoOtherCalls();
        courseRepository.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
        gateway.Verify(gateway => gateway.VerifyNotificationAsync(
            It.IsAny<PaymentNotificationRequest>(),
            cancellationToken), Times.Once);
    }

    private static (
        ProcessPaymentNotificationCommandHandler Handler,
        Mock<IPaymentGateway> Gateway) CreateHandlerForNotification(
            PaymentNotificationResult notification,
            Mock<IPaymentRepository> paymentRepository,
            Mock<IEnrollmentRepository> enrollmentRepository,
            Mock<ICourseRepository> courseRepository,
            Mock<IPaymentNotificationUnitOfWork> unitOfWork)
    {
        const string rawBody = "{\"event\":\"payment.notification\"}";
        const string signature = "valid-signature";

        var gateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        gateway
            .Setup(service => service.VerifyNotificationAsync(
                new PaymentNotificationRequest(rawBody, signature),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        var handler = new ProcessPaymentNotificationCommandHandler(
            gateway.Object,
            paymentRepository.Object,
            enrollmentRepository.Object,
            courseRepository.Object,
            unitOfWork.Object,
            new Mock<ILogger<ProcessPaymentNotificationCommandHandler>>().Object);

        return (handler, gateway);
    }

    private static ProcessPaymentNotificationCommand CreateNotificationCommand()
    {
        return new ProcessPaymentNotificationCommand(
            "{\"event\":\"payment.notification\"}",
            "valid-signature");
    }
}
