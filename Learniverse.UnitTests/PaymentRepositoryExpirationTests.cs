using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.UnitTests;

public sealed class PaymentRepositoryExpirationTests
{
    [Fact]
    public async Task ExpirePendingAsync_ExpiresOnlyPendingPaymentsPastTheirExpiry()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new SqliteAppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var now = DateTime.UtcNow;
        var expiredPending = CreatePayment(now.AddHours(1));
        var activePending = CreatePayment(now.AddHours(2));
        var paidPayment = CreatePayment(now.AddHours(1));
        paidPayment.MarkAsPaid("provider-transaction-1");

        context.Payments.AddRange(expiredPending, activePending, paidPayment);
        context.Entry(expiredPending).Property<byte[]>("RowVersion").CurrentValue = [1];
        context.Entry(activePending).Property<byte[]>("RowVersion").CurrentValue = [2];
        context.Entry(paidPayment).Property<byte[]>("RowVersion").CurrentValue = [3];
        await context.SaveChangesAsync();

        context.Entry(expiredPending)
            .Property(payment => payment.ExpiresAtUtc)
            .CurrentValue = now.AddMinutes(-5);
        context.Entry(paidPayment)
            .Property(payment => payment.ExpiresAtUtc)
            .CurrentValue = now.AddMinutes(-5);
        await context.SaveChangesAsync();

        var repository = new PaymentRepository(context);
        var expiredCount = await repository.ExpirePendingAsync(
            now,
            CancellationToken.None);

        var storedStatuses = await context.Payments
            .AsNoTracking()
            .ToDictionaryAsync(payment => payment.Id, payment => payment.Status);

        Assert.Equal(1, expiredCount);
        Assert.Equal(PaymentStatus.Expired, storedStatuses[expiredPending.Id]);
        Assert.Equal(PaymentStatus.Pending, storedStatuses[activePending.Id]);
        Assert.Equal(PaymentStatus.Paid, storedStatuses[paidPayment.Id]);
    }

    private static Payment CreatePayment(DateTime expiresAtUtc)
    {
        return Payment.Create(
            "student-1",
            Guid.NewGuid(),
            100m,
            "EGP",
            expiresAtUtc);
    }

    private sealed class SqliteAppDbContext : AppDbContext
    {
        public SqliteAppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Payment>()
                .Property<byte[]>("RowVersion")
                .ValueGeneratedNever();
        }
    }
}
