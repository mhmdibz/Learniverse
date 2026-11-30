using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Identity;
using Learniverse.Application.Interfaces.Payments;
using Learniverse.Infrastructure.Authentication;
using Learniverse.Infrastructure.Caching;
using Learniverse.Infrastructure.Payments;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Learniverse.Application.Interfaces.Email;
using Learniverse.Infrastructure.Email;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Caching.StackExchangeRedis;

namespace Learniverse.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis");

        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            if (environment.IsDevelopment())
            {
                redisConnectionString = "localhost:6379";
            }
            else
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:Redis must be configured outside Development.");
            }
        }

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnectionString;
            options.InstanceName = "Learniverse:";
        });

        services.AddSingleton<ICacheService, RedisCacheService>();

        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        services.AddHostedService<PaymentExpirationBackgroundService>();
        services.AddHostedService<RefreshTokenCleanupService>();

        services.AddOptions<PaymobOptions>()
            .BindConfiguration(PaymobOptions.SectionName);

        services.AddHttpClient<IPaymentGateway, PaymobPaymentGateway>();

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateOnStart();
        services.AddOptions<BootstrapAdminOptions>()
    .BindConfiguration(BootstrapAdminOptions.SectionName);
        services.AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
    });
        services.AddAuthorization();

        services.AddOptions<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>(
                (bearerOptions, jwtOptions) =>
                {
                    bearerOptions.TokenValidationParameters =
                        new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidateAudience = true,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,

                            ValidIssuer = jwtOptions.Value.Issuer,
                            ValidAudience = jwtOptions.Value.Audience,

                            IssuerSigningKey =
                                new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(
                                        jwtOptions.Value.SecretKey))
                        };
                });

        services.AddSingleton<
            IValidateOptions<JwtOptions>,
            JwtOptionsValidator>();
        services.AddOptions<RefreshTokenOptions>()
            .BindConfiguration(RefreshTokenOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<
            IValidateOptions<RefreshTokenOptions>,
            RefreshTokenOptionsValidator>();
        services.AddSingleton<
        IValidateOptions<BootstrapAdminOptions>,
        BootstrapAdminOptionsValidator>();
        var passwordResetOptions = services
            .AddOptions<PasswordResetLinkOptions>()
            .BindConfiguration(PasswordResetLinkOptions.SectionName);

        services.AddSingleton<
            IValidateOptions<PasswordResetLinkOptions>,
            PasswordResetLinkOptionsValidator>();

        services.AddScoped<
            IPasswordResetLinkBuilder,
            PasswordResetLinkBuilder>();

        var emailConfirmationOptions = services
            .AddOptions<EmailConfirmationLinkOptions>()
            .BindConfiguration(EmailConfirmationLinkOptions.SectionName);

        services.AddSingleton<
            IValidateOptions<EmailConfirmationLinkOptions>,
            EmailConfirmationLinkOptionsValidator>();

        services.AddScoped<
            IEmailConfirmationLinkBuilder,
            EmailConfirmationLinkBuilder>();

        var resendOptions = services
            .AddOptions<ResendOptions>()
            .BindConfiguration(ResendOptions.SectionName);

        services.AddSingleton<
            IValidateOptions<ResendOptions>,
            ResendOptionsValidator>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            passwordResetOptions.ValidateOnStart();
            emailConfirmationOptions.ValidateOnStart();
            resendOptions.ValidateOnStart();

            services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
            {
                client.BaseAddress = new Uri("https://api.resend.com/");
            });
        }

        return services;
    }
}
