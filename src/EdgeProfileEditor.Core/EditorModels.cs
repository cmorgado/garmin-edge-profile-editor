using System.Text.Json.Serialization;

namespace EdgeProfileEditor.Core;

public sealed class DataFieldDefinition
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("isGraph")]
    public bool IsGraph { get; set; }

    [JsonPropertyName("minSlotSize")]
    public string MinSlotSize { get; set; } = "half";

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("supportedGenerations")]
    public List<string> SupportedGenerations { get; set; } = ["x30", "x40", "x50"];

    [JsonPropertyName("exclusiveToGeneration")]
    public string? ExclusiveToGeneration { get; set; }

    [JsonPropertyName("fitFieldId")]
    public int? FitFieldId { get; set; }

    public bool IsGenerationExclusive =>
        !string.IsNullOrWhiteSpace(ExclusiveToGeneration) ||
        (SupportedGenerations.Count > 0 && SupportedGenerations.Count < 3);

    public bool SupportsGeneration(string generation) =>
        SupportedGenerations.Count == 0 ||
        SupportedGenerations.Contains(generation, StringComparer.OrdinalIgnoreCase);
}

public sealed class ScreenSlotTemplate
{
    [JsonPropertyName("slotIndex")]
    public int SlotIndex { get; set; }

    [JsonPropertyName("size")]
    public string Size { get; set; } = "half";

    [JsonPropertyName("gridColumn")]
    public string? GridColumn { get; set; }

    [JsonPropertyName("gridRow")]
    public string? GridRow { get; set; }

    [JsonPropertyName("isHero")]
    public bool IsHero { get; set; }
}

public sealed class ScreenTemplateDefinition
{
    [JsonPropertyName("templateId")]
    public string TemplateId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = "data";

    [JsonPropertyName("fitLayoutCode")]
    public int FitLayoutCode { get; set; }

    [JsonPropertyName("fitFieldCount")]
    public int FitFieldCount { get; set; }

    [JsonPropertyName("gridColumns")]
    public string GridColumns { get; set; } = "1fr";

    [JsonPropertyName("gridRows")]
    public string? GridRows { get; set; }

    [JsonPropertyName("hasOverlay")]
    public bool HasOverlay { get; set; }

    [JsonPropertyName("slots")]
    public List<ScreenSlotTemplate> Slots { get; set; } = [];
}

public sealed class DeviceProfileDefinition
{
    [JsonPropertyName("deviceId")]
    public string DeviceId { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("generation")]
    public string Generation { get; set; } = "x30";

    [JsonPropertyName("group")]
    public string Group { get; set; } = "Edge x30";

    [JsonPropertyName("screenWidth")]
    public int ScreenWidth { get; set; } = 246;

    [JsonPropertyName("screenHeight")]
    public int ScreenHeight { get; set; } = 322;

    [JsonPropertyName("isTouch")]
    public bool IsTouch { get; set; }

    [JsonPropertyName("fitProductIds")]
    public List<int> FitProductIds { get; set; } = [];

    [JsonPropertyName("templates")]
    public List<ScreenTemplateDefinition> Templates { get; set; } = [];
}

public sealed class EditorScreen
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Screen";
    public string TemplateId { get; set; } = "4-field-a";
    public Dictionary<int, int?> SlotFieldIds { get; set; } = [];
    public Dictionary<int, ushort> SlotRawFitFieldIds { get; set; } = [];
    public ushort? FitSlotIndex { get; set; }
    public byte? FitScreenType { get; set; }
    public byte? FitLayoutVariant { get; set; }
    public bool IsContextualFitScreen { get; set; }
}

public sealed class ScreenPresetDefinition
{
    [JsonPropertyName("presetId")]
    public string PresetId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("subtitle")]
    public string Subtitle { get; set; } = string.Empty;

    [JsonPropertyName("badge")]
    public string? Badge { get; set; }

    [JsonPropertyName("templateId")]
    public string TemplateId { get; set; } = "5-field-a";

    [JsonPropertyName("recommendedTheme")]
    public string RecommendedTheme { get; set; } = "dark";

    [JsonPropertyName("slotFieldIds")]
    public Dictionary<string, int> SlotFieldIds { get; set; } = [];
}

public sealed record EditorLayoutExport(
    string ProfileName,
    string Generation,
    DateTime ExportedUtc,
    IReadOnlyList<EditorScreen> Screens);

public sealed record ScreenValidationWarning(
    Guid ScreenId,
    string ScreenName,
    int SlotIndex,
    int FieldId,
    string FieldName,
    string Message);

public static class EditorValidator
{
    public static IReadOnlyList<ScreenValidationWarning> ValidateScreens(
        IEnumerable<EditorScreen> screens,
        IReadOnlyDictionary<string, ScreenTemplateDefinition> templatesById,
        IReadOnlyDictionary<int, DataFieldDefinition> fieldsById,
        string? generation = null,
        bool requireFitFieldIds = false)
    {
        var warnings = new List<ScreenValidationWarning>();

        foreach (var screen in screens)
        {
            if (!templatesById.TryGetValue(screen.TemplateId, out var template))
            {
                continue;
            }

            foreach (var slot in template.Slots)
            {
                if (!screen.SlotFieldIds.TryGetValue(slot.SlotIndex, out var fieldId) || fieldId is null)
                {
                    continue;
                }

                if (!fieldsById.TryGetValue(fieldId.Value, out var field))
                {
                    continue;
                }

                if (requireFitFieldIds && field.FitFieldId is null)
                {
                    warnings.Add(new ScreenValidationWarning(
                        ScreenId: screen.Id,
                        ScreenName: screen.Name,
                        SlotIndex: slot.SlotIndex,
                        FieldId: field.Id,
                        FieldName: field.Name,
                        Message: $"'{field.Name}' does not have a verified Garmin FIT field ID yet and cannot be exported to .fit."));
                }

                if (!string.IsNullOrWhiteSpace(generation) && !field.SupportsGeneration(generation))
                {
                    warnings.Add(new ScreenValidationWarning(
                        ScreenId: screen.Id,
                        ScreenName: screen.Name,
                        SlotIndex: slot.SlotIndex,
                        FieldId: field.Id,
                        FieldName: field.Name,
                        Message: $"'{field.Name}' is not supported on Garmin Edge {generation} (supports: {string.Join(", ", field.SupportedGenerations)})."));
                }

                var requiresFull = field.IsGraph ||
                                   string.Equals(field.MinSlotSize, "full", StringComparison.OrdinalIgnoreCase);
                var isHalfSlot = string.Equals(slot.Size, "half", StringComparison.OrdinalIgnoreCase);

                if (requiresFull && isHalfSlot)
                {
                    warnings.Add(new ScreenValidationWarning(
                        ScreenId: screen.Id,
                        ScreenName: screen.Name,
                        SlotIndex: slot.SlotIndex,
                        FieldId: field.Id,
                        FieldName: field.Name,
                        Message: $"'{field.Name}' requires a full-width slot, but slot #{slot.SlotIndex + 1} on '{screen.Name}' is half-width. The Edge may reject or truncate it."));
                }
            }
        }

        return warnings;
    }
}
