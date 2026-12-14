using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;
using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Services;

public class UsersService : IUsersService
{
    private readonly AppDbContext _db;
    private readonly ILogger<UsersService> _logger;

    public UsersService(AppDbContext db, ILogger<UsersService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<UserResponseDto>> ListAsync(UsersQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var query = _db.Users.Include(u => u.DoctorProfile).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q.Role) && UserRoles.All.Contains(q.Role))
            query = query.Where(u => u.Role == q.Role);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term) || (u.Phone != null && u.Phone.Contains(term)));
        }

        query = query.OrderBy(u => u.FullName);

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<UserResponseDto>
        {
            Items = items.Select(AuthService.MapUser).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<UserResponseDto> GetByIdAsync(int id)
    {
        var user = await _db.Users.Include(u => u.DoctorProfile).AsNoTracking().FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User {id} not found.");
        return AuthService.MapUser(user);
    }

    public async Task<UserResponseDto> CreateAsync(CreateUserDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email))
            throw new ConflictException($"A user with email '{dto.Email}' already exists.");

        var user = new User
        {
            FullName = dto.FullName.Trim(),
            Email = dto.Email.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            Role = dto.Role,
            Phone = dto.Phone,
            IsActive = true
        };

        _db.Users.Add(user);

        if (dto.Role == UserRoles.Doctor)
        {
            if (string.IsNullOrWhiteSpace(dto.Specialty) || string.IsNullOrWhiteSpace(dto.LicenseNumber))
                throw new BadRequestException("Specialty and LicenseNumber are required for doctor accounts.");
            user.DoctorProfile = new DoctorProfile
            {
                Specialty = dto.Specialty!.Trim(),
                LicenseNumber = dto.LicenseNumber!.Trim(),
                ConsultationFee = dto.ConsultationFee ?? 0m
            };
        }

        await _db.SaveChangesAsync();
        _logger.LogInformation("User {Email} created with role {Role}.", user.Email, user.Role);
        return await GetByIdAsync(user.Id);
    }

    public async Task<UserResponseDto> UpdateAsync(int id, UpdateUserDto dto)
    {
        var user = await _db.Users.Include(u => u.DoctorProfile).FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User {id} not found.");

        user.FullName = dto.FullName.Trim();
        user.Phone = dto.Phone;
        user.IsActive = dto.IsActive;

        await _db.SaveChangesAsync();
        return AuthService.MapUser(user);
    }

    public async Task ResetPasswordAsync(int id, ResetPasswordDto dto)
    {
        var user = await _db.Users.FindAsync(id)
            ?? throw new NotFoundException($"User {id} not found.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Password reset for user {Email} by an administrator.", user.Email);
    }
}
