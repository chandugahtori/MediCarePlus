using Healthcare.Api.DTOs;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")] // user management is Admin-only
public class UsersController : ControllerBase
{
    private readonly IUsersService _users;

    public UsersController(IUsersService users) => _users = users;

    /// <summary>Paged user list; filter by role or search (Admin).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<UserResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? role = null,
        [FromQuery] string? search = null)
    {
        return Ok(await _users.ListAsync(new UsersQuery(page, pageSize, role, search)));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id) => Ok(await _users.GetByIdAsync(id));

    /// <summary>Create a staff or patient account (Admin).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {
        var created = await _users.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Update name/phone/active flag (Admin).</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserDto dto)
    {
        return Ok(await _users.UpdateAsync(id, dto));
    }

    /// <summary>Reset a user's password (Admin).</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordDto dto)
    {
        await _users.ResetPasswordAsync(id, dto);
        return Ok(new { message = "Password reset successfully." });
    }
}
