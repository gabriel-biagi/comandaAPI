using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using comandaAPI.Models.DTOs.Request;
using comandaAPI.Models.DTOs.Response;
using comandaAPI.Services.Interfaces;
using comandaAPI.Infrastructure.Configuration;
using comandaAPI.Infrastructure.Repositories;
using comandaAPI.Infrastructure.Data.Context;
using comandaAPI.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace comandaAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;
    private readonly IRefreshTokenRepository _repo;
    private readonly ComandaDbContext _context;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IConfiguration configuration,
        ITokenService tokenService,
        ILogger<AuthController> logger,
        IRefreshTokenRepository repo,
        ComandaDbContext context)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _configuration = configuration;
        _tokenService = tokenService;
        _logger = logger;
        _repo = repo;
        _context = context;
    }

    [HttpPost("login")]
    [EnableRateLimiting(LoginRateLimit.PolicyName)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        try
        {
            var user = await _userManager.FindByNameAsync(request.Username);
            var signInResult = user is null
                ? SignInResult.Failed
                : await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

            if (user is null || !signInResult.Succeeded)
            {
                // Unknown and locked out users skip the password check. Hashing here keeps the
                // response time similar, so it does not reveal which users exist.
                if (user is null || signInResult.IsLockedOut)
                    _userManager.PasswordHasher.HashPassword(new ApplicationUser(), request.Password);

                _logger.LogWarning(
                    "Login attempt failed for user {Username}. User exists: {UserExists}, locked out: {IsLockedOut}",
                    request.Username,
                    user is not null,
                    signInResult.IsLockedOut);

                return Unauthorized(new LoginResponse
                {
                    Success = false,
                    Message = "Usuário ou senha inválidos, ou conta temporariamente bloqueada."
                });
            }

            await StartSessionAsync(user);

            _logger.LogInformation("User {Username} logged in successfully", request.Username);
            return Ok(new LoginResponse { Success = true, Message = "Login successful" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected login error");
            return StatusCode(500, new { error = "An unexpected error occurred" });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            _logger.LogWarning("Logout attempt by unauthenticated user");
            return Unauthorized(new { error = "User not authenticated" });
        }

        await _repo.RemoveAllByUserIdAsync(userId);
        DeleteAuthCookies();
        _logger.LogInformation("User {UserId} logged out from all devices", userId);
        return Ok("Logged out successfully");
    }

    [HttpGet("user-logged")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _userManager.FindByNameAsync(
            User.FindFirst(ClaimTypes.Name)?.Value);
        if (user is null)
            return NotFound(new { error = "User not found" });
        return Ok(new { message = $"User is logged in {user.UserName}" });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> RefreshToken()
    {
        if (!Request.Cookies.TryGetValue("refreshToken", out var refreshToken))
            return Unauthorized(new { error = "Refresh token is missing" });

        var refreshTokenEntity = await _repo.GetByHashedTokenAsync(_tokenService.HashRefreshToken(refreshToken));
        if (refreshTokenEntity is null)
            return Unauthorized(new { error = "Invalid or expired refresh token" });

        var user = await _userManager.FindByIdAsync(refreshTokenEntity.UserId);
        if (user is null)
            return Unauthorized(new { error = "User not found" });

        // Saved together with the new token by StartSessionAsync.
        await _repo.RemoveAsync(refreshTokenEntity);
        await StartSessionAsync(user);

        return Ok(new { message = "Access token refreshed successfully" });
    }

    [HttpPost("register")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var userExists = await _userManager.FindByNameAsync(request.UserName);
        if (userExists != null)
            return BadRequest(new RegisterResponse { Success = false, Message = "User already exists!" });

        var user = new ApplicationUser
        {
            UserName = request.UserName,
            Email = request.Email,
            SecurityStamp = Guid.NewGuid().ToString()
        };

        // User and role are saved together: without the commit, nothing is persisted.
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var result = await _userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            _logger.LogError("Failed to create user {UserName}: {Errors}", request.UserName, string.Join(", ", result.Errors.Select(e => e.Description)));
            return BadRequest(new RegisterResponse { Success = false, Message = string.Join(", ", result.Errors.Select(e => e.Description)) });
        }

        var userRole = await _userManager.AddToRoleAsync(user, "Employee");
        if (!userRole.Succeeded)
        {
            _logger.LogError("Failed to assign role to user {UserName}: {Errors}", request.UserName, string.Join(", ", userRole.Errors.Select(e => e.Description)));
            return BadRequest(new RegisterResponse { Success = false, Message = string.Join(", ", userRole.Errors.Select(e => e.Description)) });
        }

        await transaction.CommitAsync();

        _logger.LogInformation("User {UserName} created successfully with role Employee", request.UserName);
        return Ok(new RegisterResponse { Success = true, Message = "User created successfully" });
    }

    [HttpPost("change-password")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        var user = await _userManager.FindByNameAsync(userName);

        if (user == null)
            return BadRequest(new { error = "User not found" });

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);

        if (!result.Succeeded)
            return BadRequest(result.Errors);

        await _repo.RemoveAllByUserIdAsync(user.Id);
        await transaction.CommitAsync();

        DeleteAuthCookies();
        _logger.LogInformation("User {UserId} changed the password and was logged out from all devices", user.Id);
        return Ok("Password changed successfully");
    }

    // Used by login and refresh. Only the hash of the refresh token is stored: the original
    // value exists only in the user's cookie.
    private async Task StartSessionAsync(ApplicationUser user)
    {
        var authClaims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, user.UserName!),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id)
        };

        var userRoles = await _userManager.GetRolesAsync(user);
        foreach (var userRole in userRoles)
            authClaims.Add(new Claim(ClaimTypes.Role, userRole));

        var accessToken = _tokenService.GenerateAccessToken(authClaims, _configuration);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var now = DateTime.UtcNow;
        var refreshTokenExpiresAt = now.AddDays(_configuration.GetValue<int>("JWT:RefreshTokenValidityInDays"));

        await _repo.AddAsync(new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            HashedToken = _tokenService.HashRefreshToken(refreshToken),
            ExpiresAt = refreshTokenExpiresAt,
            CreatedAt = now
        });
        await _repo.SaveChangesAsync();

        AppendAuthCookie("accessToken", new JwtSecurityTokenHandler().WriteToken(accessToken), accessToken.ValidTo);
        AppendAuthCookie("refreshToken", refreshToken, refreshTokenExpiresAt);
    }

    private void AppendAuthCookie(string name, string value, DateTime expiresAt)
    {
        var environment = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();

        Response.Cookies.Append(name, value, new CookieOptions
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment(),
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expiresAt
        });
    }

    private void DeleteAuthCookies()
    {
        Response.Cookies.Delete("accessToken");
        Response.Cookies.Delete("refreshToken");
    }
}
