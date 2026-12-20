using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Interfaces.Identity;
using FeatureHub.Application.Common.Models.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace FeatureHub.Infrastructure.Identity;

public class IdentityService : IIdentityService
{
    private const int DefaultLockoutSeconds = 300;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IJwtTokenService<ApplicationUser> _tokenService;
    private readonly IConfiguration _configuration;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IJwtTokenService<ApplicationUser> tokenService,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _configuration = configuration;
    }

    private int GetRefreshTokenExpirationMinutes()
    {
        return _configuration.GetSection("JwtSettings").GetValue<int>("RefreshTokenExpirationMinutes", 10080);
    }

    public async Task<LoginResponse?> LoginAsync(string username, string password)
    {
        var user = await _userManager.FindByNameAsync(username);

        if (user == null)
            return null;

        var result = await _signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);
            var retryAfter = lockoutEnd.HasValue
                ? (int)Math.Ceiling((lockoutEnd.Value - DateTimeOffset.UtcNow).TotalSeconds)
                : DefaultLockoutSeconds;

            throw new AccountLockedOutException(retryAfter);
        }

        if (!result.Succeeded)
            return null;

        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _tokenService.GenerateAccessToken(user, roles);
        var refreshToken = _tokenService.GenerateRefreshToken();

        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiryTime = DateTimeOffset.UtcNow.AddMinutes(GetRefreshTokenExpirationMinutes());
        await _userManager.UpdateAsync(user);

        return new LoginResponse { AccessToken = accessToken, RefreshToken = refreshToken };
    }

    public async Task<LoginResponse?> RefreshTokenAsync(string expiredAccessToken, string refreshToken)
    {
        var principal = _tokenService.GetPrincipalFromExpiredToken(expiredAccessToken);

        if (principal == null || principal.Identity == null)
            return null;

        var user = await _userManager.FindByNameAsync(principal.Identity.Name!);

        if (user == null)
            return null;

        if (user.RefreshToken != refreshToken || user.RefreshTokenExpiryTime <= DateTimeOffset.UtcNow)
            return null;

        var roles = await _userManager.GetRolesAsync(user);
        var newAccessToken = _tokenService.GenerateAccessToken(user, roles);
        var newRefreshToken = _tokenService.GenerateRefreshToken();

        user.RefreshToken = newRefreshToken;
        user.RefreshTokenExpiryTime = DateTimeOffset.UtcNow.AddMinutes(GetRefreshTokenExpirationMinutes());
        await _userManager.UpdateAsync(user);

        return new LoginResponse { AccessToken = newAccessToken, RefreshToken = newRefreshToken };
    }
}
