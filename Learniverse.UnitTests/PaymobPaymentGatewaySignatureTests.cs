using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Infrastructure.Payments;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Learniverse.UnitTests;

public sealed class PaymobPaymentGatewaySignatureTests
{
    private const string HmacSecret = "unit-test-paymob-hmac-secret";
    private const string CreatedAt = "2026-12-03T12:00:00";
    private const string Currency = "EGP";
    private const string TransactionId = "12345";
    private const string IntegrationId = "98765";
    private const string OrderId = "54321";
    private const string OwnerId = "111";
    private const string Pan = "2346";
    private const string SubType = "Visa";
    private const string SourceType = "card";

    [Fact]
    public async Task VerifyNotificationAsync_WhenSignatureMatches_ReturnsVerifiedTransaction()
    {
        using var httpClient = CreateHttpClient();
        var gateway = CreateGateway(httpClient, HmacSecret);
        var rawBody = CreateNotificationBody();
        var signature = CreateSignature(HmacSecret);

        var result = await gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest(rawBody, signature),
            CancellationToken.None);

        Assert.True(result.IsVerified);
        Assert.Equal("merchant-order-1", result.PaymentReference);
        Assert.Equal(10_000L, result.AmountInMinorUnits);
        Assert.Equal(Currency, result.Currency);
        Assert.Equal(TransactionId, result.ProviderTransactionId);
        Assert.Equal(PaymentNotificationStatus.Succeeded, result.Status);
    }

    [Fact]
    public async Task VerifyNotificationAsync_WhenSignatureDoesNotMatch_ReturnsUnverified()
    {
        using var httpClient = CreateHttpClient();
        var gateway = CreateGateway(httpClient, HmacSecret);
        var signature = Convert.FromHexString(CreateSignature(HmacSecret));
        signature[0] ^= 0xFF;

        var result = await gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest(
                CreateNotificationBody(),
                Convert.ToHexString(signature)),
            CancellationToken.None);

        Assert.False(result.IsVerified);
        Assert.Null(result.PaymentReference);
        Assert.Null(result.AmountInMinorUnits);
        Assert.Equal(PaymentNotificationStatus.Unrecognized, result.Status);
    }

    [Fact]
    public async Task VerifyNotificationAsync_WhenRawBodyIsInvalidJson_ReturnsUnverified()
    {
        using var httpClient = CreateHttpClient();
        var gateway = CreateGateway(httpClient, HmacSecret);

        var result = await gateway.VerifyNotificationAsync(
            new PaymentNotificationRequest("{invalid-json", CreateSignature(HmacSecret)),
            CancellationToken.None);

        Assert.False(result.IsVerified);
        Assert.Equal(PaymentNotificationStatus.Unrecognized, result.Status);
    }

    private static PaymobPaymentGateway CreateGateway(
        HttpClient httpClient,
        string hmacSecret)
    {
        var options = Options.Create(new PaymobOptions
        {
            ApiBaseUrl = "https://paymob.test/",
            HmacSecret = hmacSecret
        });

        return new PaymobPaymentGateway(
            httpClient,
            options,
            NullLogger<PaymobPaymentGateway>.Instance);
    }

    private static HttpClient CreateHttpClient()
    {
        return new HttpClient(new NoNetworkHandler());
    }

    private static string CreateNotificationBody()
    {
        var payload = new
        {
            type = "TRANSACTION",
            obj = new
            {
                amount_cents = 10_000,
                created_at = CreatedAt,
                currency = Currency,
                error_occured = false,
                has_parent_transaction = false,
                id = 12_345,
                integration_id = 98_765,
                is_3d_secure = false,
                is_auth = true,
                is_capture = true,
                is_refunded = false,
                is_standalone_payment = true,
                is_voided = false,
                order = new
                {
                    id = 54_321,
                    merchant_order_id = "merchant-order-1"
                },
                owner = 111,
                pending = false,
                source_data = new
                {
                    pan = Pan,
                    sub_type = SubType,
                    type = SourceType
                },
                success = true
            }
        };

        return JsonSerializer.Serialize(payload);
    }

    private static string CreateSignature(string hmacSecret)
    {
        var hmacInput = string.Concat(
            "10000",
            CreatedAt,
            Currency,
            "false",
            "false",
            TransactionId,
            IntegrationId,
            "false",
            "true",
            "true",
            "false",
            "true",
            "false",
            OrderId,
            OwnerId,
            "false",
            Pan,
            SubType,
            SourceType,
            "true");

        var signature = HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(hmacSecret),
            Encoding.UTF8.GetBytes(hmacInput));

        return Convert.ToHexString(signature);
    }

    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException(
                "Notification signature verification must not make an HTTP request.");
        }
    }
}
