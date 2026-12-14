using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public interface IAiRegistrationService
{
    /// <summary>Extract demographics from free text (ID card OCR dump, notes, etc.).</summary>
    Task<AiExtractionResultDto> ExtractFromTextAsync(string text);

    /// <summary>
    /// Extract demographics from an ID-card image. Uses OpenAI vision (gpt-4o-mini) when
    /// OPENAI_API_KEY is configured; without a key returns a clear message and no prefill.
    /// </summary>
    Task<AiExtractionResultDto> ExtractFromImageAsync(Stream image, string fileName, string contentType);
}
