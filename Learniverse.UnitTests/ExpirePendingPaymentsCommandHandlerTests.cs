using Learniverse.Application.Features.Payments.Commands.ExpirePendingPayments;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Moq;

namespace Learniverse.UnitTests;

public sealed class ExpirePendingPaymentsCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenPaymentsAreExpired_CommitsAndReturnsExpiredCount()
    {
        const int expiredCount = 3;
        var cancellationToken = CancellationToken.None;
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.ExpirePendingAsync(
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(expiredCount);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.CommitTransactionAsync(cancellationToken))
            .Returns(Task.CompletedTask);

        var handler = new ExpirePendingPaymentsCommandHandler(
            paymentRepository.Object,
            unitOfWork.Object);

        var result = await handler.Handle(
            new ExpirePendingPaymentsCommand(),
            cancellationToken);

        Assert.Equal(expiredCount, result);
        paymentRepository.Verify(repository => repository.ExpirePendingAsync(
            It.Is<DateTime>(time => time.Kind == DateTimeKind.Utc),
            cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(cancellationToken), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(work => work.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRepositoryFails_RollsBackAndRethrows()
    {
        var cancellationToken = CancellationToken.None;
        var paymentRepository = new Mock<IPaymentRepository>(MockBehavior.Strict);
        paymentRepository
            .Setup(repository => repository.ExpirePendingAsync(
                It.IsAny<DateTime>(),
                cancellationToken))
            .ThrowsAsync(new InvalidOperationException("Database operation failed."));

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.BeginTransactionAsync(
                cancellationToken,
                System.Data.IsolationLevel.ReadCommitted))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(work => work.RollbackTransactionAsync(CancellationToken.None))
            .Returns(Task.CompletedTask);

        var handler = new ExpirePendingPaymentsCommandHandler(
            paymentRepository.Object,
            unitOfWork.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new ExpirePendingPaymentsCommand(),
            cancellationToken));

        unitOfWork.Verify(work => work.BeginTransactionAsync(
            cancellationToken,
            System.Data.IsolationLevel.ReadCommitted), Times.Once);
        unitOfWork.Verify(work => work.RollbackTransactionAsync(
            CancellationToken.None), Times.Once);
        unitOfWork.Verify(work => work.CommitTransactionAsync(
            It.IsAny<CancellationToken>()), Times.Never);
    }
}
