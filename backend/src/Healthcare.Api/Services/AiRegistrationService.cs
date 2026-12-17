using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Healthcare.Api.DTOs;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.Services;

/// <summary>
/// AI-assisted patient registration. When OPENAI_API_KEY is set (env var, or OpenAI:ApiKey
/// in configuration — env wins, never hardcoded) demographics are extracted with OpenAI
/// vision (gpt-4o-mini). Without a key, free text is parsed with deterministic regexes and
/// image uploads return a clear "no key" message so the front desk can type the data.
/// </summary>
public partial class AiRegistrationService : IAiRegistrationService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<AiRegistrationService> _logger;

    public AiRegistrationService(IHttpClientFactory httpClientFactory, IConfiguration config,
        ILogger<AiRegistrationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public async Task<AiExtractionResultDto> ExtractFromTextAsync(string text)
    {
        var apiKey = ResolveApiKey();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                var result = await ExtractViaOpenAiAsync(apiKey, text: text);
                if (result is not null)
                    return result;
                _logger.LogWarning("OpenAI extraction returned nothing usable; falling back to local parser.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OpenAI extraction failed; falling back to local parser.");
            }
        }

        return new AiExtractionResultDto
        {
            Prefill = ParseTextLocally(text),
            Source = "LocalParser",
            Message = string.IsNullOrWhiteSpace(apiKey)
                ? "OPENAI_API_KEY is not set; extracted with the local text parser. Verify all fields."
                : "OpenAI was unavailable; extracted with the local text parser. Verify all fields."
        };
    }

    public async Task<AiExtractionResultDto> ExtractFromImageAsync(Stream image, string fileName, string contentType)
    {
        if (image is null || image.Length == 0)
            throw new ArgumentException("No image content received.");
        if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Uploaded file '{fileName}' is not an image (content type {contentType}).");

        const int maxBytes = 8 * 1024 * 1024;
        if (image.Length > maxBytes)
            throw new ArgumentException("Image exceeds the 8 MB limit.");

        var apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogInformation("Image extraction requested but OPENAI_API_KEY is not configured.");
            return new AiExtractionResultDto
            {
                Source = "None",
                Message = "Image extraction requires an OpenAI API key, which is not configured. " +
                          "Set the OPENAI_API_KEY environment variable (or OpenAI:ApiKey in configuration) " +
                          "or enter the patient's details manually, or paste the card text and use the text endpoint."
            };
        }

        using var ms = new MemoryStream();
        await image.CopyToAsync(ms);
        var base64 = Convert.ToBase64String(ms.ToArray());

        try
        {
            var result = await ExtractViaOpenAiAsync(apiKey, imageBase64: base64, imageMimeType: contentType);
            if (result is not null)
                return result;
            throw new InvalidOperationException("OpenAI returned an empty extraction for the uploaded image.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OpenAI vision extraction failed for file {File}.", fileName);
            throw new InvalidOperationException(
                $"The AI service could not read '{fileName}'. Check the image quality (clear, well-lit, " +
                $"ID card fully visible) and try again, or enter the details manually.", ex);
        }
    }

    // ---------------- OpenAI path ----------------

    private async Task<AiExtractionResultDto?> ExtractViaOpenAiAsync(
        string apiKey, string? text = null, string? imageBase64 = null, string? imageMimeType = null)
    {
        var model = _config["OpenAI:Model"] ?? "gpt-4o-mini";
        var baseUrl = _config["OpenAI:BaseUrl"] ?? "https://api.openai.com/v1";
        var timeoutSeconds = int.TryParse(_config["OpenAI:TimeoutSeconds"], out var t) ? t : 60;

        var client = _httpClientFactory.CreateClient("openai");
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        object?[] userContent = (text is not null, imageBase64 is not null) switch
        {
            (true, false) => new object[] { new { type = "text", text = text } },
            (false, true) => new object[]
            {
                new { type = "text", text = "Extract the demographics from this ID card image." },
                new { type = "image_url", image_url = new { url = $"data:{imageMimeType};base64,{imageBase64}" } }
            },
            _ => new object[]
            {
                new { type = "text", text = text ?? "" },
                new { type = "image_url", image_url = new { url = $"data:{imageMimeType};base64,{imageBase64}" } }
            }
        };

        var messages = new object[]
        {
            new
            {
                role = "system",
                content = "You extract patient demographics for a hospital registration form. " +
                         "Return ONLY a valid JSON object (no markdown, no explanation) with these keys (use null when absent, never invent data): " +
                         "firstName, lastName, dob (YYYY-MM-DD), age (number), gender (\"Male\"|\"Female\"|\"Other\"|\"Unknown\"), " +
                         "bloodGroup, phone, email, address, city, state, zip, " +
                         "emergencyContactName, emergencyContactPhone, insuranceProvider, insuranceNumber."
            },
            new { role = "user", content = userContent }
        };

        var endpoint = $"{baseUrl.TrimEnd('/')}/chat/completions";
        var responseJson = await SendChatCompletionAsync(client, endpoint, apiKey, model, messages, useJsonMode: true);
        if (responseJson is null)
            return null;

        using var doc = JsonDocument.Parse(responseJson);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        var cleanedJson = ExtractJsonObject(content);
        if (string.IsNullOrWhiteSpace(cleanedJson))
            return null;

        using var extraction = JsonDocument.Parse(cleanedJson);
        var root = extraction.RootElement;

        return new AiExtractionResultDto
        {
            Prefill = new PatientPrefillDto
            {
                FirstName = GetString(root, "firstName"),
                LastName = GetString(root, "lastName"),
                DOB = GetDate(root, "dob"),
                Age = GetInt(root, "age"),
                Gender = ParseGender(GetString(root, "gender")),
                BloodGroup = GetString(root, "bloodGroup"),
                Phone = GetString(root, "phone"),
                Email = GetString(root, "email"),
                Address = GetString(root, "address"),
                City = GetString(root, "city"),
                State = GetString(root, "state"),
                Zip = GetString(root, "zip"),
                EmergencyContactName = GetString(root, "emergencyContactName"),
                EmergencyContactPhone = GetString(root, "emergencyContactPhone"),
                InsuranceProvider = GetString(root, "insuranceProvider"),
                InsuranceNumber = GetString(root, "insuranceNumber")
            },
            Source = baseUrl.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase) ? "OpenRouter" : "OpenAI",
            Model = model,
            Message = "Extracted with AI. Review every field before saving the patient."
        };
    }

    private async Task<string?> SendChatCompletionAsync(
        HttpClient client, string endpoint, string apiKey, string model, object[] messages, bool useJsonMode)
    {
        object payload = useJsonMode
            ? new { model, response_format = new { type = "json_object" }, temperature = 0, messages }
            : new { model, temperature = 0, messages };

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
        if (endpoint.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase))
            request.Headers.TryAddWithoutValidation("X-Title", "MediCarePlus");
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request);
        if (!response.IsSuccessStatusCode && useJsonMode && (int)response.StatusCode is 400 or 422)
        {
            _logger.LogInformation("Model {Model} rejected json_object response_format ({Status}); retrying without it.", model, (int)response.StatusCode);
            return await SendChatCompletionAsync(client, endpoint, apiKey, model, messages, useJsonMode: false);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private static string? ExtractJsonObject(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();
        var start = s.IndexOf('{');
        var end = s.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return s[start..(end + 1)];
    }

    private string? ResolveApiKey()
    {
        var env = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        return !string.IsNullOrWhiteSpace(env) ? env : _config["OpenAI:ApiKey"];
    }

    // ---------------- Local fallback parser ----------------

    /// <summary>Deterministic extraction from free text: labelled fields, emails, phones, dates.</summary>
    internal static PatientPrefillDto ParseTextLocally(string text)
    {
        var prefill = new PatientPrefillDto();

        var firstNameLabel = MatchLabel(text, "first name") ?? MatchLabel(text, "given name");
        var lastNameLabel = MatchLabel(text, "last name") ?? MatchLabel(text, "surname") ?? MatchLabel(text, "family name");
        var name = firstNameLabel is null
            ? MatchLabel(text, "name") ?? MatchLabel(text, "patient")
            : null;

        if (firstNameLabel is not null || lastNameLabel is not null)
        {
            prefill.FirstName = firstNameLabel;
            prefill.LastName = lastNameLabel;
        }
        else if (name is not null)
        {
            ApplyFullName(prefill, name);
        }
        else
        {
            var guessedName = GuessLeadingName(text);
            if (guessedName is not null)
                ApplyFullName(prefill, guessedName);
        }

        prefill.DOB = MatchDate(text, new[] { "dob", "date of birth", "birth date", "born" });
        prefill.Age = MatchInt(text, "age");
        if (prefill.DOB is not null && prefill.Age is null)
            prefill.Age = ComputeAge(prefill.DOB.Value);

        var genderWord = MatchLabel(text, "gender") ?? MatchLabel(text, "sex");
        prefill.Gender = genderWord is not null ? ParseGender(genderWord) : GuessGender(text);

        prefill.BloodGroup = MatchLabel(text, "blood group") ?? MatchLabel(text, "blood") ?? MatchBloodGroup(text);
        prefill.Phone = MatchPhone(text) ?? MatchLabel(text, "phone") ?? MatchLabel(text, "mobile") ?? MatchLabel(text, "contact");
        prefill.Email = MatchEmail(text) ?? MatchLabel(text, "email") ?? MatchLabel(text, "mail");

        // Address: prefer an explicit labelled line (captured to end of line, stopping before
        // any trailing labelled field on single-line inputs); else a bare street-looking line.
        var addressLine = MatchLabelToEnd(text, "address") ?? MatchAddressLine(text);
        if (addressLine is not null)
        {
            addressLine = Regex.Replace(addressLine,
                @",\s*(?:insurance(?:\s+provider|\s+number)?|insurer|provider|policy(?:\s+no|\s+number)?|emergency(?:\s+contact)?|blood(?:\s+group)?|phone|mobile|email|dob|date\s+of\s+birth)\b.*$",
                "", RegexOptions.IgnoreCase).Trim(' ', ',', '.');

            var usTail = Regex.Match(addressLine,
                @"^(.*?)(?:,\s*([A-Za-z][A-Za-z .]+?)(?:,\s*|\s+)([A-Za-z]{2})\s+(\d{5}(?:-\d{4})?))\s*$",
                RegexOptions.IgnoreCase);
            var inTail = Regex.Match(addressLine,
                @"^(.*?),\s*([A-Za-z][A-Za-z .]+?)\s+(\d{6})\s*$",
                RegexOptions.IgnoreCase);
            if (usTail.Success)
            {
                prefill.Address = usTail.Groups[1].Value.Trim();
                prefill.City ??= usTail.Groups[2].Value.Trim();
                prefill.State ??= usTail.Groups[3].Value.ToUpperInvariant();
                prefill.Zip ??= usTail.Groups[4].Value;
            }
            else if (inTail.Success)
            {
                prefill.Address = inTail.Groups[1].Value.Trim();
                prefill.City ??= inTail.Groups[2].Value.Trim();
                prefill.Zip ??= inTail.Groups[3].Value;
            }
            else
            {
                prefill.Address = addressLine.Trim();
            }
        }

        prefill.City ??= MatchLabel(text, "city") ?? MatchLabel(text, "town");
        prefill.State ??= MatchLabel(text, "state");
        prefill.Zip ??= MatchLabel(text, "zip code") ?? MatchLabel(text, "zip") ?? MatchLabel(text, "postal code") ?? MatchLabel(text, "pin") ?? MatchZip(text);
        prefill.EmergencyContactName = MatchLabel(text, "emergency contact") ?? MatchLabel(text, "emergency");
        if (prefill.EmergencyContactName is not null)
        {
            // strip a trailing phone number from the contact's name
            prefill.EmergencyContactName =
                Regex.Replace(prefill.EmergencyContactName, @"\s*\+?\d[\d\s\-()]{6,}\s*$", "").Trim();
        }
        prefill.EmergencyContactPhone = MatchPhoneAfter(text, "emergency");

        // Insurance: longest labels first so "Insurance Number:" is not swallowed by "Insurance:".
        var provider = MatchLabel(text, "insurance provider") ?? MatchLabel(text, "provider")
            ?? MatchLabel(text, "insurer") ?? MatchLabel(text, "insurance");
        prefill.InsuranceNumber = MatchLabel(text, "policy no") ?? MatchLabel(text, "policy number")
            ?? MatchLabel(text, "policy") ?? MatchLabel(text, "insurance number") ?? MatchLabel(text, "member id");
        if (provider is not null)
        {
            var split = Regex.Match(provider, @"^(.*?)\s+policy\s+([A-Za-z0-9\-]+)$", RegexOptions.IgnoreCase);
            if (split.Success)
            {
                provider = split.Groups[1].Value.Trim();
                prefill.InsuranceNumber ??= split.Groups[2].Value.Trim();
            }
            else if (prefill.InsuranceNumber is null)
            {
                var sameLine = Regex.Match(text, $@"insurance(?:\s+provider)?\s*[:\-]\s*{Regex.Escape(provider)}\s*,\s*([A-Za-z0-9\-]{{4,}})", RegexOptions.IgnoreCase);
                if (sameLine.Success)
                    prefill.InsuranceNumber = sameLine.Groups[1].Value.Trim();
            }
        }
        prefill.InsuranceProvider = provider;

        return prefill;
    }

    /// <summary>Like MatchLabel but captures to the end of the line (keeps commas, used for addresses).</summary>
    private static string? MatchLabelToEnd(string text, string label)
    {
        var m = Regex.Match(text, $@"{Regex.Escape(label)}\s*(?:is)?\s*[:\-]?\s*([^\n]+)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim(' ', '.', '\t') : null;
    }

    private static string? MatchLabel(string text, string label)
    {
        var m = Regex.Match(text, $@"{Regex.Escape(label)}\s*(?:is)?\s*[:\-]?\s*([^\n,;]+)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim(' ', '.', '\t') : null;
    }

    private static DateTime? MatchDate(string text, string[] labels)
    {
        foreach (var label in labels)
        {
            var value = MatchLabel(text, label);
            if (value is not null && TryParseDate(value, out var parsed)) return parsed;
        }
        // Any bare date anywhere.
        var m = Regex.Match(text, @"\b(\d{4}-\d{2}-\d{2})\b|\b(\d{1,2}[/\-.]\d{1,2}[/\-.]\d{2,4})\b");
        if (m.Success && TryParseDate(m.Value, out var d)) return d;
        return null;
    }

    private static bool TryParseDate(string value, out DateTime date)
    {
        value = value.Trim();
        var formats = new[] { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "MM/dd/yyyy", "M/d/yyyy", "dd-MM-yyyy", "dd.MM.yyyy" };
        foreach (var f in formats)
            if (DateTime.TryParseExact(value, f, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out date))
                return true;
        return DateTime.TryParse(value, out date);
    }

    private static int? MatchInt(string text, string label)
    {
        var value = MatchLabel(text, label);
        if (value is not null && int.TryParse(Regex.Match(value, @"\d+").Value, out var i) && i > 0 && i < 130)
            return i;
        var m = Regex.Match(text, @"\b(?:age|aged)\s*[:\-]?\s*(\d{1,3})\b", RegexOptions.IgnoreCase);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var a) && a > 0 && a < 130) return a;
        return null;
    }

    private static string? MatchEmail(string text)
    {
        var m = Regex.Match(text, @"[\w.+-]+@[\w-]+\.[\w.]{2,}");
        return m.Success ? m.Value : null;
    }

    private static void ApplyFullName(PatientPrefillDto prefill, string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 2)
        {
            prefill.FirstName = parts[0];
            prefill.LastName = string.Join(" ", parts[1..]);
        }
        else if (parts.Length == 1)
        {
            prefill.FirstName = parts[0];
        }
    }

    private static string? GuessLeadingName(string text)
    {
        var firstSegment = Regex.Split(text.Trim(), @"[\n,;]+").FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(firstSegment)) return null;
        if (firstSegment.Contains(':') || firstSegment.Any(char.IsDigit)) return null;
        var m = Regex.Match(firstSegment, @"^([A-Za-z][A-Za-z'.-]+(?:\s+[A-Za-z][A-Za-z'.-]+){1,2})$");
        return m.Success ? m.Groups[1].Value : null;
    }

    private static string? MatchPhone(string text)
    {
        var m = Regex.Match(text, @"(?:\+?\d{1,3}[\s-]?)?(?:\(?\d{3}\)?[\s-]?\d{3}[\s-]?\d{4}|\d{5}[\s-]?\d{5}|\d{10})");
        return m.Success ? m.Value.Trim() : null;
    }

    private static string? MatchPhoneAfter(string text, string keyword)
    {
        var m = Regex.Match(text, $@"{Regex.Escape(keyword)}[^\n]*?(\+?\d[\d\s\-(){{}}]{{7,}})", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static string? MatchBloodGroup(string text)
    {
        var m = Regex.Match(text, @"\b(?:O|A|B|AB)[+-]");
        return m.Success ? m.Value : null;
    }

    private static string? MatchZip(string text)
    {
        var pin = Regex.Match(text, @"(?<![A-Za-z0-9-])\d{6}\b");
        if (pin.Success) return pin.Value;
        var m = Regex.Match(text, @"(?<=[A-Za-z]{2}\s)\d{5}(?:-\d{4})?\b|\b\d{5}-\d{4}\b");
        return m.Success ? m.Value : null;
    }

    private static string? MatchAddressLine(string text)
    {
        foreach (var rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Regex.IsMatch(rawLine, @"^(?:insurance|emergency|phone|email|dob|name)\b", RegexOptions.IgnoreCase))
                continue;
            if (Regex.IsMatch(rawLine, @"\b(?:street|st|avenue|ave|road|rd|lane|ln|drive|dr|court|ct|blvd|flat|apt|floor|block|sector|nagar|marg)\b", RegexOptions.IgnoreCase))
                return rawLine.Trim();
        }
        return null;
    }

    private static Gender GuessGender(string text)
    {
        if (Regex.IsMatch(text, @"\b(male|man|boy|m)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, @"\bfemale\b", RegexOptions.IgnoreCase))
            return Gender.Male;
        if (Regex.IsMatch(text, @"\bfemale|woman|girl|f\b", RegexOptions.IgnoreCase))
            return Gender.Female;
        return Gender.Unknown;
    }

    private static Gender ParseGender(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Gender.Unknown;
        var v = value.Trim().ToLowerInvariant();
        if (v.Contains("fem") || v == "f") return Gender.Female;
        if (v.Contains("mal") || v == "m") return Gender.Male;
        if (v.Contains("oth") || v.Contains("non")) return Gender.Other;
        return Gender.Unknown;
    }

    private static int ComputeAge(DateTime dob)
    {
        var today = DateTime.Today;
        var age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age)) age--;
        return age;
    }

    // ---------------- JSON helpers ----------------

    private static string? GetString(JsonElement root, string key)
    {
        if (root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
        {
            var v = el.GetString();
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }
        return null;
    }

    private static int? GetInt(JsonElement root, string key)
    {
        if (root.TryGetProperty(key, out var el))
        {
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var i)) return i;
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var s)) return s;
        }
        return null;
    }

    private static DateTime? GetDate(JsonElement root, string key)
    {
        if (root.TryGetProperty(key, out var el))
        {
            if (el.ValueKind == JsonValueKind.String &&
                DateTime.TryParse(el.GetString(), out var d))
                return DateTime.SpecifyKind(d.Date, DateTimeKind.Unspecified);
            if (el.ValueKind == JsonValueKind.String && el.GetString() is { Length: 0 })
                return null;
        }
        return null;
    }
}
