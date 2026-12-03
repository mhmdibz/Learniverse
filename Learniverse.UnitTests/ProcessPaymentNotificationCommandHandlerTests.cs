using Learniverse.Application.Features.Payments.Commands.ProcessPaymentNotification;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Application.Interfaces.Repositories;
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
}
