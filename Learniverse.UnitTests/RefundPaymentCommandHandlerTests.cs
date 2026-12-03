using Learniverse.Application.Exceptions;
using Learniverse.Application.Features.Payments.Commands.RefundPayment;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Moq;

namespace Learniverse.UnitTests;

public sealed class RefundPaymentCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenProviderAcceptsRefund_MarksRefundPendingAndReturnsStatus()
    {
        var fixture = CreateFixture(
            new PaymentRefundResult(PaymentRefundStatus.Accepted));

        var response = await fixture.Handler.Handle(
            new RefundPaymentCommand(fixture.Payment.Id),
            CancellationToken.None);

        var refundRequest = Assert.IsType<PaymentRefundRequest>(
            fixture.GetRefundRequest());

        Assert.Equal(fixture.Payment.Id, response.PaymentId);
        Assert.Equal(RefundStatus.Pending.ToString(), response.RefundStatus);
        Assert.Equal(PaymentStatus.Paid, fixture.Payment.Status);
        Assert.Equal(RefundStatus.Pending, fixture.Payment.RefundStatus);
        Assert.Equal("provider-transaction-1", refundRequest.ProviderTransactionId);
        Assert.Equal(10_000L, refundRequest.AmountInMinorUnits);

        fixture.PaymentRepository.Verify(repository => repository.GetByIdAsync(
            fixture.Payment.Id,
            CancellationToken.None), Times.Once);
        fixture.PaymentGateway.Verify(gateway => gateway.RefundAsync(
            It.IsAny<PaymentRefundRequest>(),
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.BeginTransactionAsync(
            CancellationToken.None,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.CommitTransactionAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(PaymentRefundStatus.Rejected, typeof(PaymentRefundRejectedException), RefundStatus.Rejected)]
    [InlineData(PaymentRefundStatus.Unknown, typeof(PaymentRefundOutcomeUnknownException), RefundStatus.OutcomeUnknown)]
    public async Task Handle_WhenProviderRejectsOrCannotConfirmRefund_UpdatesRefundStatusAndThrows(
        PaymentRefundStatus providerStatus,
        Type expectedExceptionType,
        RefundStatus expectedRefundStatus)
    {
        var fixture = CreateFixture(new PaymentRefundResult(providerStatus));

        var exception = await Record.ExceptionAsync(() => fixture.Handler.Handle(
            new RefundPaymentCommand(fixture.Payment.Id),
            CancellationToken.None));

        Assert.Equal(expectedExceptionType, exception?.GetType());
        Assert.Equal(PaymentStatus.Paid, fixture.Payment.Status);
        Assert.Equal(expectedRefundStatus, fixture.Payment.RefundStatus);
        fixture.PaymentGateway.Verify(gateway => gateway.RefundAsync(
            It.IsAny<PaymentRefundRequest>(),
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Exactly(2));
        fixture.UnitOfWork.Verify(work => work.CommitTransactionAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private static RefundPaymentFixture CreateFixture(
        PaymentRefundResult providerResult)
    {
        var payment = Payment.Create(
            "student-1",
            Guid.NewGuid(),
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.MarkAsPaid("provider-transaction-1");

        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByIdAsync(
                payment.Id,
                CancellationToken.None))
            .ReturnsAsync(payment);

        PaymentRefundRequest? refundRequest = null;
        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.RefundAsync(
                It.IsAny<PaymentRefundRequest>(),
                CancellationToken.None))
            .Callback<PaymentRefundRequest, CancellationToken>(
                (request, _) => refundRequest = request)
            .ReturnsAsync(providerResult);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                CancellationToken.None,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(CancellationToken.None))
            .ReturnsAsync(1);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(CancellationToken.None))
            .Returns(Task.CompletedTask);

        var handler = new RefundPaymentCommandHandler(
            paymentRepository.Object,
            paymentGateway.Object,
            unitOfWork.Object);

        return new RefundPaymentFixture(
            payment,
            handler,
            paymentRepository,
            paymentGateway,
            unitOfWork,
            () => refundRequest);
    }

    private sealed record RefundPaymentFixture(
        Payment Payment,
        RefundPaymentCommandHandler Handler,
        Mock<IPaymentRepository> PaymentRepository,
        Mock<IPaymentGateway> PaymentGateway,
        Mock<IUnitOfWork> UnitOfWork,
        Func<PaymentRefundRequest?> GetRefundRequest);
}
