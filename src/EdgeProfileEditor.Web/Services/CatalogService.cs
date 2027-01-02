using System.Text.Json;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Web.Services;

public sealed class CatalogService
{
    private readonly Lazy<(
        IReadOnlyList<DataFieldDefinition> Fields,
        IReadOnlyList<ScreenTemplateDefinition> Templates,
        IReadOnlyList<ScreenTemplateDefinition> SpecialTemplates,
        IReadOnlyList<ScreenPresetDefinition> Presets,
        IReadOnlyList<DeviceProfileDefinition> Devices)> _data;

    public CatalogService(IWebHostEnvironment env)
    {
        _data = new Lazy<(
            IReadOnlyList<DataFieldDefinition>,
            IReadOnlyList<ScreenTemplateDefinition>,
            IReadOnlyList<ScreenTemplateDefinition>,
            IReadOnlyList<ScreenPresetDefinition>,
            IReadOnlyList<DeviceProfileDefinition>)>(() =>
        {
            var dataDir = Path.Combine(env.WebRootPath, "data");
            var fieldsPath = Path.Combine(dataDir, "field-library.json");
            var templatesPath = Path.Combine(dataDir, "screen-templates.json");
            var presetsPath = Path.Combine(dataDir, "screen-presets.json");
            var devicesPath = Path.Combine(dataDir, "device-layouts.json");

            var fields = JsonSerializer.Deserialize<List<DataFieldDefinition>>(File.ReadAllText(fieldsPath)) ?? [];
            var templates = JsonSerializer.Deserialize<List<ScreenTemplateDefinition>>(File.ReadAllText(templatesPath)) ?? [];
            var specialTemplates = templates
                .Where(t => string.Equals(t.Category, "special", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var presets = File.Exists(presetsPath)
                ? JsonSerializer.Deserialize<List<ScreenPresetDefinition>>(File.ReadAllText(presetsPath)) ?? []
                : [];
            var devices = File.Exists(devicesPath)
                ? JsonSerializer.Deserialize<List<DeviceProfileDefinition>>(File.ReadAllText(devicesPath)) ?? []
                : [];

            return (fields, templates, specialTemplates, presets, devices);
        });
    }

    public IReadOnlyList<DataFieldDefinition> Fields => _data.Value.Fields;
    public IReadOnlyList<ScreenTemplateDefinition> Templates => _data.Value.Templates;
    public IReadOnlyList<ScreenTemplateDefinition> SpecialTemplates => _data.Value.SpecialTemplates;
    public IReadOnlyList<ScreenPresetDefinition> Presets => _data.Value.Presets;
    public IReadOnlyList<DeviceProfileDefinition> Devices => _data.Value.Devices;

    public IReadOnlyDictionary<int, DataFieldDefinition> FieldsById =>
        _data.Value.Fields.ToDictionary(f => f.Id);

    public IReadOnlyDictionary<string, ScreenTemplateDefinition> TemplatesById =>
        _data.Value.Templates.ToDictionary(t => t.TemplateId, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, DeviceProfileDefinition> DevicesById =>
        _data.Value.Devices.ToDictionary(d => d.DeviceId, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ScreenTemplateDefinition> GetTemplatesForDevice(string? deviceId)
    {
        if (!string.IsNullOrWhiteSpace(deviceId) &&
            DevicesById.TryGetValue(deviceId, out var device) &&
            device.Templates.Count > 0)
        {
            return [.. device.Templates, .. SpecialTemplates];
        }

        return Templates;
    }

    public IReadOnlyDictionary<string, ScreenTemplateDefinition> GetTemplatesByIdForDevice(string? deviceId) =>
        GetTemplatesForDevice(deviceId)
            .GroupBy(t => t.TemplateId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
}
