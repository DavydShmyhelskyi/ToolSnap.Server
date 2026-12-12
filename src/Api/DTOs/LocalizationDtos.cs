namespace Api.DTOs;

public record LanguageDto(string Code, string Name);

public record TranslationsDto(string Language, string Version, IReadOnlyDictionary<string, string> Entries);

public record SetTranslationDto(string Key, string Value);

public record PreferencesDto(string? LanguageCode, string? Theme, string? AccentColor, string CompanyLanguageCode);

public record SetPreferencesDto(string? LanguageCode = null, string? Theme = null, string? AccentColor = null);

public record SetCompanyLanguageDto(string LanguageCode);
