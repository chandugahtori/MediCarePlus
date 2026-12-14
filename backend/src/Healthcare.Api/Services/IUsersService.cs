using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public record UsersQuery(int Page = 1, int PageSize = 10, string? Role = null, string? Search = null);

public interface IUsersService
{
    Task<PagedResult<UserResponseDto>> ListAsync(UsersQuery query);
    Task<UserResponseDto> GetByIdAsync(int id);
    Task<UserResponseDto> CreateAsync(CreateUserDto dto);
    Task<UserResponseDto> UpdateAsync(int id, UpdateUserDto dto);
    Task ResetPasswordAsync(int id, ResetPasswordDto dto);
}
