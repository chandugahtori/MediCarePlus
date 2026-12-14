using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public interface IAuthService
{
    /// <summary>Validates credentials and returns a signed JWT with the user's role claim.</summary>
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request);

    Task ChangePasswordAsync(int userId, ChangePasswordDto request);

    Task<UserResponseDto> GetCurrentUserAsync(int userId);
}
