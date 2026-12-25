using Learniverse.Application.Common.Constants;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Identity;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using System.Text;

namespace Learniverse.Infrastructure.Authentication;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public IdentityService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    SignInManager<ApplicationUser> signInManager,
    IUnitOfWork unitOfWork,
    IRefreshTokenRepository refreshTokenRepository)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _signInManager = signInManager;
        _unitOfWork = unitOfWork;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task<string?> GetFullNameAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);

        return user?.FullName;
    }

    public Task<RegisterResult> CreateStudentUserAsync(string fullName, string userName, string email, string password, CancellationToken cancellationToken) =>
        CreateUserWithRoleAsync(fullName, userName, email, password, Roles.Student, false, cancellationToken);

    public Task<RegisterResult> CreateInstructorUserAsync(string fullName, string userName, string email, string password, CancellationToken cancellationToken) =>
        CreateUserWithRoleAsync(fullName, userName, email, password, Roles.Instructor, true, cancellationToken);

    private async Task<RegisterResult> CreateUserWithRoleAsync(string fullName, string userName, string email, string password, string role, bool emailConfirmed, CancellationToken cancellationToken)
    {
        if (!await _roleManager.RoleExistsAsync(role))
            return RegisterResult.Failure(new[] { $"{role} role does not exist." });

        var user = new ApplicationUser { UserName = userName, Email = email, FullName = fullName, EmailConfirmed = emailConfirmed };
        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
            return RegisterResult.Failure(createResult.Errors.Select(error => error.Description).ToArray());

        var roleResult = await _userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
            return RegisterResult.Failure(roleResult.Errors.Select(error => error.Description).ToArray());

        return RegisterResult.Success(user.Id);
    }

    public async Task<RegisterResult>
    RegisterStudentAsync(
            string fullName,
            string userName,
            string email,
            string password,
            CancellationToken cancellationToken)
    {
        if (!await _roleManager.RoleExistsAsync(Roles.Student))
        {
            return RegisterResult.Failure(
    new[] { "Student role does not exist." });
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        var transactionCompleted = false;

        try
        {
            var user = new ApplicationUser
            {
                UserName = userName,
                Email = email,
                FullName = fullName
            };

            var createResult =
                await _userManager.CreateAsync(user, password);

            if (!createResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                transactionCompleted = true;

                var errors = createResult.Errors
                    .Select(error => error.Description)
                    .ToArray();

                return RegisterResult.Failure(errors);
            }

            var roleResult =
                await _userManager.AddToRoleAsync(user, Roles.Student);

            if (!roleResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                transactionCompleted = true;

                var errors = roleResult.Errors
                    .Select(error => error.Description)
                    .ToArray();

                return RegisterResult.Failure(errors);
            }

            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            transactionCompleted = true;

            return RegisterResult.Success(user.Id);
        }
        catch
        {
            if (!transactionCompleted)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            }

            throw;
        }
    }
    public async Task<RegisterResult> RegisterInstructorAsync(
        string fullName,
        string userName,
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        if (!await _roleManager.RoleExistsAsync(Roles.Instructor))
        {
            return RegisterResult.Failure(new[] { "Instructor role does not exist." });
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        var transactionCompleted = false;

        try
        {
            var user = new ApplicationUser
            {
                UserName = userName,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                transactionCompleted = true;
                return RegisterResult.Failure(createResult.Errors.Select(error => error.Description).ToArray());
            }

            var roleResult = await _userManager.AddToRoleAsync(user, Roles.Instructor);
            if (!roleResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                transactionCompleted = true;
                return RegisterResult.Failure(roleResult.Errors.Select(error => error.Description).ToArray());
            }

            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            transactionCompleted = true;
            return RegisterResult.Success(user.Id);
        }
        catch
        {
            if (!transactionCompleted)
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

            throw;
        }
    }

    public async Task<AuthenticationResult> AuthenticateAsync(
     string identifier,
     string password,
     CancellationToken cancellationToken)
    {
        ApplicationUser? user;

        if (identifier.Contains('@'))
        {
            user = await _userManager.FindByEmailAsync(identifier);
        }
        else
        {
            user = await _userManager.FindByNameAsync(identifier);
        }

        if (user is null)
        {
            return AuthenticationResult.Failure(
                AuthenticationFailureReason.InvalidCredentials);
        }

        var signInResult =
            await _signInManager.CheckPasswordSignInAsync(
                user,
                password,
                lockoutOnFailure: true);

        if (signInResult.Succeeded)
        {
            var roles = await _userManager.GetRolesAsync(user);

            var authenticatedUser = new AuthenticatedUser(
                user.Id,
                roles.ToArray());

            return AuthenticationResult.Success(authenticatedUser);
        }

        if (signInResult.IsLockedOut)
        {
            return AuthenticationResult.Failure(
                AuthenticationFailureReason.LockedOut);
        }

        if (signInResult.IsNotAllowed)
        {
            return AuthenticationResult.Failure(
                AuthenticationFailureReason.NotAllowed);
        }

        return AuthenticationResult.Failure(
            AuthenticationFailureReason.InvalidCredentials);
    }
    public async Task<string?> GenerateEmailConfirmationTokenAsync(
        string email,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(email);

        if (user is null || user.EmailConfirmed)
        {
            return null;
        }

        return await _userManager.GenerateEmailConfirmationTokenAsync(user);
    }

    public async Task<bool> ConfirmEmailAsync(
        string email,
        string token,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(email);

        if (user is null || !TryDecodeBase64Url(token, out var identityToken))
        {
            return false;
        }

        var result = await _userManager.ConfirmEmailAsync(user, identityToken);

        return result.Succeeded;
    }

    public async Task<string?> GeneratePasswordResetTokenAsync(
    string email,
    CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(email);

        if (user is null)
        {
            return null;
        }

        return await _userManager.GeneratePasswordResetTokenAsync(user);
    }

    public async Task<PasswordResetResult> ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(email);

        if (user is null || !TryDecodeBase64Url(token, out var identityToken))
        {
            return PasswordResetResult.Failure(
                new[] { "The password reset token is invalid or expired." });
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        var transactionCompleted = false;

        try
        {
            var result = await _userManager.ResetPasswordAsync(
                user,
                identityToken,
                newPassword);

            if (!result.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync(
                    CancellationToken.None);
                transactionCompleted = true;

                return PasswordResetResult.Failure(
                    result.Errors.Select(error => error.Description));
            }

            var now = DateTime.UtcNow;
            var activeRefreshTokens = await _refreshTokenRepository
                .GetActiveByUserIdAsync(
                    user.Id,
                    now,
                    cancellationToken);

            foreach (var refreshToken in activeRefreshTokens)
            {
                refreshToken.Revoke(now);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            transactionCompleted = true;

            return PasswordResetResult.Success();
        }
        catch
        {
            if (!transactionCompleted)
            {
                await _unitOfWork.RollbackTransactionAsync(
                    CancellationToken.None);
            }

            throw;
        }
    }

    private static bool TryDecodeBase64Url(
        string value,
        out string decoded)
    {
        decoded = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value
            .Replace('-', '+')
            .Replace('_', '/');

        normalized = (normalized.Length % 4) switch
        {
            0 => normalized,
            2 => normalized + "==",
            3 => normalized + "=",
            _ => string.Empty
        };

        if (normalized.Length == 0)
        {
            return false;
        }

        try
        {
            decoded = Encoding.UTF8.GetString(
                Convert.FromBase64String(normalized));

            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
