using Healthcare.Api.DTOs;
using Healthcare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthcare.Api.Controllers;

[ApiController]
[Route("api/ai-registration")]
[Authorize(Roles = "FrontDesk,Admin,Doctor")]
public class AiRegistrationController : ControllerBase
{
    private readonly IAiRegistrationService _ai;

    public AiRegistrationController(IAiRegistrationService ai) => _ai = ai;

    /// <summary>
    /// Extract demographics from free text (typed or pasted). Uses OpenAI when configured,
    /// otherwise the local deterministic parser.
    /// </summary>
    [HttpPost("extract-from-text")]
    [ProducesResponseType(typeof(AiExtractionResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtractFromText([FromBody] AiTextExtractionRequestDto request)
    {
        return Ok(await _ai.ExtractFromTextAsync(request.Text));
    }

    /// <summary>
    /// Upload an ID-card image (multipart/form-data, field 'image') and receive a
    /// pre-filled PatientCreateDto-compatible extraction. Requires OPENAI_API_KEY.
    /// </summary>
    [HttpPost("extract-from-image")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType(typeof(AiExtractionResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtractFromImage(IFormFile image)
    {
        if (image is null || image.Length == 0)
            return BadRequest(new { error = "Upload an image file in the 'image' form field." });

        await using var stream = image.OpenReadStream();
        return Ok(await _ai.ExtractFromImageAsync(stream, image.FileName, image.ContentType));
    }
}
