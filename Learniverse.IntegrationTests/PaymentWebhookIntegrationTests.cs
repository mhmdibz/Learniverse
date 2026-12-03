using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Domain.Enums;
using Learniverse.Infrastructure.Authentication;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Learniverse.IntegrationTests;

public sealed class PaymentWebhookIntegrationTests
    : IClassFixture<PaymentWebhookIntegrationFixture>
{
    private readonly PaymentWebhookIntegrationFixture _fixture;

    public PaymentWebhookIntegrationTests(
        PaymentWebhookIntegrationFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task VerifiedSuccessfulWebhook_PersistsPaymentAndEnrollment()
    {
        var scenario = await _fixture.CreateScenarioAsync();
        var notification = CreateNotification(
            scenario.ExternalReference,
            scenario.AmountInMinorUnits);

        using var response = await _fixture.SendNotificationAsync(notification);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var state = await _fixture.ReadStateAsync(scenario);

        Assert.Equal(PaymentStatus.Paid, state.PaymentStatus);
        Assert.Equal(
            EnrollmentProvisioningStatus.Completed,
            state.ProvisioningStatus);
        Assert.Equal(
            notification.ProviderTransactionId,
            state.ProviderTransactionId);
        Assert.Equal(1, state.EnrollmentCount);
        Assert.Equal(EnrollmentStatus.Active, state.EnrollmentStatus);
    }

    [Fact]
    public async Task DuplicateSuccessfulWebhook_DoesNotCreateAnotherEnrollment()
    {
        var scenario = await _fixture.CreateScenarioAsync();
        var notification = CreateNotification(
            scenario.ExternalReference,
            scenario.AmountInMinorUnits);

        using var firstResponse =
            await _fixture.SendNotificationAsync(notification);
        using var duplicateResponse =
            await _fixture.SendNotificationAsync(notification);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);

        var state = await _fixture.ReadStateAsync(scenario);

        Assert.Equal(PaymentStatus.Paid, state.PaymentStatus);
        Assert.Equal(
            EnrollmentProvisioningStatus.Completed,
            state.ProvisioningStatus);
        Assert.Equal(1, state.EnrollmentCount);
        Assert.Equal(EnrollmentStatus.Active, state.EnrollmentStatus);
    }

    private static SignedPaymobNotification CreateNotification(
        string externalReference,
        long amountInMinorUnits)
    {
        const string createdAt = "2026-12-04T12:00:00";
        const string currency = "EGP";
        const int integrationId = 98765;
        const int orderId = 54321;
        const int ownerId = 111;
        const string pan = "2346";
        const string subType = "Visa";
        const string sourceType = "card";

        var providerTransactionId = Random.Shared
            .Next(100_000, 999_999)
            .ToString(CultureInfo.InvariantCulture);

        var payload = new
        {
            type = "TRANSACTION",
            obj = new
            {
                amount_cents = amountInMinorUnits,
                created_at = createdAt,
                currency,
                error_occured = false,
                has_parent_transaction = false,
                id = long.Parse(
                    providerTransactionId,
                    CultureInfo.InvariantCulture),
                integration_id = integrationId,
                is_3d_secure = false,
                is_auth = true,
                is_capture = true,
                is_refunded = false,
                is_standalone_payment = true,
                is_voided = false,
                order = new
                {
                    id = orderId,
                    merchant_order_id = externalReference
                },
                owner = ownerId,
                pending = false,
                source_data = new
                {
                    pan,
                    sub_type = subType,
                    type = sourceType
                },
                success = true
            }
        };

        var rawBody = JsonSerializer.Serialize(payload);
        var hmacInput = string.Concat(
            amountInMinorUnits.ToString(CultureInfo.InvariantCulture),
            createdAt,
            currency,
            "false",
            "false",
            providerTransactionId,
            integrationId.ToString(CultureInfo.InvariantCulture),
            "false",
            "true",
            "true",
            "false",
            "true",
            "false",
            orderId.ToString(CultureInfo.InvariantCulture),
            ownerId.ToString(CultureInfo.InvariantCulture),
            "false",
            pan,
            subType,
            sourceType,
            "true");

        var signature = HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(
                ApiIntegrationTestFactory.TestPaymobHmacSecret),
            Encoding.UTF8.GetBytes(hmacInput));

        return new SignedPaymobNotification(
            rawBody,
            Convert.ToHexString(signature),
            providerTransactionId);
    }

}

public sealed class PaymentWebhookIntegrationFixture : IAsyncLifetime
{
    private const decimal PaymentAmount = 25m;

    private readonly ApiIntegrationTestFactory _factory = new();

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _factory.WaitForSqlServerAsync();
        Client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }

    public async Task<PaymentTestScenario> CreateScenarioAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();
        var context = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var email = $"payment-integration-{Guid.NewGuid():N}@learniverse.invalid";
        var student = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Payment Integration Test User"
        };

        var userResult = await userManager.CreateAsync(student);

        if (!userResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create an integration-test user: " +
                string.Join(", ", userResult.Errors.Select(error => error.Code)));
        }

        var category = Category.Create($"PaymentIntegration-{Guid.NewGuid():N}");
        var course = Course.Create(
            $"Payment integration course {Guid.NewGuid():N}",
            "Payment integration test course description",
            PaymentAmount,
            student.Id,
            category.Id);

        course.AddSection(
            "Payment integration section",
            "Payment integration section description",
            1);
        course.Publish();

        context.Categories.Add(category);
        context.Courses.Add(course);
        await context.SaveChangesAsync();

        var externalReference = $"payment-integration-{Guid.NewGuid():N}";
        var payment = Payment.Create(
            student.Id,
            course.Id,
            PaymentAmount,
            "EGP",
            DateTime.UtcNow.AddMinutes(30));
        payment.AttachExternalReference(externalReference);

        context.Payments.Add(payment);
        await context.SaveChangesAsync();

        return new PaymentTestScenario(
            student.Id,
            course.Id,
            externalReference,
            2_500);
    }

    public async Task<HttpResponseMessage> SendNotificationAsync(
        SignedPaymobNotification notification)
    {
        return await Client.PostAsync(
            $"/api/payments/paymob/notification?hmac={notification.Signature}",
            new StringContent(
                notification.RawBody,
                Encoding.UTF8,
                "application/json"));
    }

    public async Task<PaymentProvisioningState> ReadStateAsync(
        PaymentTestScenario scenario)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var payment = await context.Payments
            .AsNoTracking()
            .SingleAsync(
                item => item.ExternalReference == scenario.ExternalReference);

        var enrollments = await context.Enrollments
            .AsNoTracking()
            .Where(item =>
                item.StudentId == scenario.StudentId &&
                item.CourseId == scenario.CourseId)
            .ToListAsync();

        return new PaymentProvisioningState(
            payment.Status,
            payment.EnrollmentProvisioningStatus,
            payment.ProviderTransactionId,
            enrollments.Count,
            enrollments.SingleOrDefault()?.Status);
    }
}

public sealed record PaymentTestScenario(
    string StudentId,
    Guid CourseId,
    string ExternalReference,
    long AmountInMinorUnits);

public sealed record SignedPaymobNotification(
    string RawBody,
    string Signature,
    string ProviderTransactionId);

public sealed record PaymentProvisioningState(
    PaymentStatus PaymentStatus,
    EnrollmentProvisioningStatus ProvisioningStatus,
    string? ProviderTransactionId,
    int EnrollmentCount,
    EnrollmentStatus? EnrollmentStatus);
