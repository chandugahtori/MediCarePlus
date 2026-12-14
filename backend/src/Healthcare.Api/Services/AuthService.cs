using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;
using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Healthcare.Api.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext db, IConfiguration config, ILogger<AuthService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
    {
        var user = await _db.Users
            .Include(u => u.DoctorProfile)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive)
            throw new ForbiddenException("This account is deactivated. Contact an administrator.");

        var (token, expiresAt) = GenerateJwt(user);

        _logger.LogInformation("User {Email} (role {Role}) logged in.", user.Email, user.Role);

        return new LoginResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = MapUser(user)
        };
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordDto request)
    {
        var user = await _db.Users.FindAsync(userId)
            ?? throw new NotFoundException("User not found.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            throw new UnauthorizedException("Current password is incorrect.");

        if (request.CurrentPassword == request.NewPassword)
            throw new BadRequestException("New password must differ from the current password.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
    }

    public async Task<UserResponseDto> GetCurrentUserAsync(int userId)
    {
        var user = await _db.Users.Include(u => u.DoctorProfile).FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new NotFoundException("User not found.");
        return MapUser(user);
    }

    private (string Token, DateTime ExpiresAt) GenerateJwt(User user)
    {
        var key = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
            throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 characters. Set it in appsettings or the environment.");

        var issuer = _config["Jwt:Issuer"] ?? "MediCarePlus.Api";
        var audience = _config["Jwt:Audience"] ?? "MediCarePlus.Client";
        var expiryMinutes = int.TryParse(_config["Jwt:ExpiryMinutes"], out var m) ? m : 120;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("name", user.FullName),
            new(ClaimTypes.Role, user.Role),
            new("role", user.Role)
        };

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    internal static UserResponseDto MapUser(User u) => new()
    {
        Id = u.Id,
        FullName = u.FullName,
        Email = u.Email,
        Role = u.Role,
        Phone = u.Phone,
        IsActive = u.IsActive,
        CreatedAt = u.CreatedAt,
        DoctorProfile = u.DoctorProfile is null ? null : new DoctorProfileDto
        {
            Id = u.DoctorProfile.Id,
            UserId = u.DoctorProfile.UserId,
            Specialty = u.DoctorProfile.Specialty,
            LicenseNumber = u.DoctorProfile.LicenseNumber,
            ConsultationFee = u.DoctorProfile.ConsultationFee
        }
    };
}
