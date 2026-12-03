using Learniverse.Application.Features.Payments.Commands.RefundPayment;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Moq;

namespace Learniverse.UnitTests;

public sealed class ReconcileRefundCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenProviderVerifiesFullRefund_MarksPaymentRefundedAndCancelsEnrollment()
    {
        var courseId = Guid.NewGuid();
        var payment = CreatePaidPaymentWithPendingRefund(courseId);
        var enrollment = Enrollment.Create("student-1", courseId);
        var fixture = CreateFixture(
            payment,
            enrollment,
            new PaymentRefundVerificationResult(
                IsVerified: true,
                IsRefunded: true,
                RefundedAmountInMinorUnits: 10_000,
                Currency: "EGP"));

        var response = await fixture.Handler.Handle(
            new ReconcileRefundCommand(payment.Id),
            CancellationToken.None);

        Assert.Equal(payment.Id, response.PaymentId);
        Assert.Equal(RefundStatus.Completed.ToString(), response.RefundStatus);
        Assert.True(response.IsVerified);
        Assert.True(response.ProviderReportsRefund);
        Assert.Equal(10_000L, response.RefundedAmountInMinorUnits);
        Assert.Equal("EGP", response.Currency);
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(RefundStatus.Completed, payment.RefundStatus);
        Assert.Equal(EnrollmentStatus.Cancelled, enrollment.Status);

        fixture.PaymentGateway.Verify(gateway => gateway.VerifyRefundAsync(
            "provider-transaction-1",
            CancellationToken.None), Times.Once);
        fixture.EnrollmentRepository.Verify(repository => repository.GetByStudentAndCourseAsync(
            "student-1",
            courseId,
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

    [Fact]
    public async Task Handle_WhenRefundVerificationIsUntrusted_MarksOutcomeUnknownWithoutTransaction()
    {
        var payment = CreatePaidPaymentWithPendingRefund(Guid.NewGuid());
        var fixture = CreateFixture(
            payment,
            enrollment: null,
            providerResult: new PaymentRefundVerificationResult(
                IsVerified: false,
                IsRefunded: false,
                RefundedAmountInMinorUnits: null,
                Currency: null));

        var response = await fixture.Handler.Handle(
            new ReconcileRefundCommand(payment.Id),
            CancellationToken.None);

        Assert.False(response.IsVerified);
        Assert.False(response.ProviderReportsRefund);
        Assert.Null(response.RefundedAmountInMinorUnits);
        Assert.Null(response.Currency);
        Assert.Equal(RefundStatus.OutcomeUnknown.ToString(), response.RefundStatus);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(RefundStatus.OutcomeUnknown, payment.RefundStatus);
        fixture.EnrollmentRepository.VerifyNoOtherCalls();
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.BeginTransactionAsync(
            It.IsAny<CancellationToken>(),
            It.IsAny<System.Data.IsolationLevel>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenProviderDoesNotReportRefund_LeavesPendingRefundUnchanged()
    {
        var payment = CreatePaidPaymentWithPendingRefund(Guid.NewGuid());
        var fixture = CreateFixture(
            payment,
            enrollment: null,
            providerResult: new PaymentRefundVerificationResult(
                IsVerified: true,
                IsRefunded: false,
                RefundedAmountInMinorUnits: null,
                Currency: "EGP"));

        var response = await fixture.Handler.Handle(
            new ReconcileRefundCommand(payment.Id),
            CancellationToken.None);

        Assert.True(response.IsVerified);
        Assert.False(response.ProviderReportsRefund);
        Assert.Equal(RefundStatus.Pending.ToString(), response.RefundStatus);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(RefundStatus.Pending, payment.RefundStatus);
        fixture.EnrollmentRepository.VerifyNoOtherCalls();
        fixture.UnitOfWork.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(9_999L, "EGP")]
    [InlineData(10_000L, "USD")]
    public async Task Handle_WhenVerifiedRefundAmountOrCurrencyDoesNotMatch_MarksOutcomeUnknown(
        long refundedAmountInMinorUnits,
        string currency)
    {
        var payment = CreatePaidPaymentWithPendingRefund(Guid.NewGuid());
        var fixture = CreateFixture(
            payment,
            enrollment: null,
            providerResult: new PaymentRefundVerificationResult(
                IsVerified: true,
                IsRefunded: true,
                RefundedAmountInMinorUnits: refundedAmountInMinorUnits,
                Currency: currency));

        var response = await fixture.Handler.Handle(
            new ReconcileRefundCommand(payment.Id),
            CancellationToken.None);

        Assert.True(response.IsVerified);
        Assert.True(response.ProviderReportsRefund);
        Assert.Equal(RefundStatus.OutcomeUnknown.ToString(), response.RefundStatus);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(RefundStatus.OutcomeUnknown, payment.RefundStatus);
        fixture.EnrollmentRepository.VerifyNoOtherCalls();
        fixture.UnitOfWork.Verify(work => work.SaveChangesAsync(
            CancellationToken.None), Times.Once);
        fixture.UnitOfWork.Verify(work => work.BeginTransactionAsync(
            It.IsAny<CancellationToken>(),
            It.IsAny<System.Data.IsolationLevel>()), Times.Never);
    }

    private static Payment CreatePaidPaymentWithPendingRefund(Guid courseId)
    {
        var payment = Payment.Create(
            "student-1",
            courseId,
            100m,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.MarkAsPaid("provider-transaction-1");
        payment.MarkRefundAsPending();
        return payment;
    }

    private static ReconcileRefundFixture CreateFixture(
        Payment payment,
        Enrollment? enrollment,
        PaymentRefundVerificationResult providerResult)
    {
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.GetByIdAsync(
                payment.Id,
                CancellationToken.None))
            .ReturnsAsync(payment);

        var enrollmentRepository = new Mock<IEnrollmentRepository>(MockBehavior.Strict);
        if (enrollment is not null)
        {
            enrollmentRepository
                .Setup(repository => repository.GetByStudentAndCourseAsync(
                    payment.StudentId,
                    payment.CourseId,
                    CancellationToken.None))
                .ReturnsAsync(enrollment);
        }

        var paymentGateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        paymentGateway
            .Setup(gateway => gateway.VerifyRefundAsync(
                "provider-transaction-1",
                CancellationToken.None))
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

        var handler = new ReconcileRefundCommandHandler(
            paymentRepository.Object,
            enrollmentRepository.Object,
            paymentGateway.Object,
            unitOfWork.Object);

        return new ReconcileRefundFixture(
            handler,
            paymentGateway,
            enrollmentRepository,
            unitOfWork);
    }

    private sealed record ReconcileRefundFixture(
        ReconcileRefundCommandHandler Handler,
        Mock<IPaymentGateway> PaymentGateway,
        Mock<IEnrollmentRepository> EnrollmentRepository,
        Mock<IUnitOfWork> UnitOfWork);
}
