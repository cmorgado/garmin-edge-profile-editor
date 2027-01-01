using System.Text.Json;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Web.Services;

public sealed class CatalogService
{
    private readonly Lazy<(
        IReadOnlyList<DataFieldDefinition> Fields,
        IReadOnlyList<ScreenTemplateDefinition> Templates,
        IReadOnlyList<ScreenPresetDefinition> Presets)> _data;

    public CatalogService(IWebHostEnvironment env)
    {
        _data = new Lazy<(
            IReadOnlyList<DataFieldDefinition>,
            IReadOnlyList<ScreenTemplateDefinition>,
            IReadOnlyList<ScreenPresetDefinition>)>(() =>
        {
            var dataDir = Path.Combine(env.WebRootPath, "data");
            var fieldsPath = Path.Combine(dataDir, "field-library.json");
            var templatesPath = Path.Combine(dataDir, "screen-templates.json");
            var presetsPath = Path.Combine(dataDir, "screen-presets.json");

            var fields = JsonSerializer.Deserialize<List<DataFieldDefinition>>(File.ReadAllText(fieldsPath)) ?? [];
            var templates = JsonSerializer.Deserialize<List<ScreenTemplateDefinition>>(File.ReadAllText(templatesPath)) ?? [];
            var presets = File.Exists(presetsPath)
                ? JsonSerializer.Deserialize<List<ScreenPresetDefinition>>(File.ReadAllText(presetsPath)) ?? []
                : [];

            return (fields, templates, presets);
        });
    }

    public IReadOnlyList<DataFieldDefinition> Fields => _data.Value.Fields;
    public IReadOnlyList<ScreenTemplateDefinition> Templates => _data.Value.Templates;
    public IReadOnlyList<ScreenPresetDefinition> Presets => _data.Value.Presets;

    public IReadOnlyDictionary<int, DataFieldDefinition> FieldsById =>
        _data.Value.Fields.ToDictionary(f => f.Id);

    public IReadOnlyDictionary<string, ScreenTemplateDefinition> TemplatesById =>
        _data.Value.Templates.ToDictionary(t => t.TemplateId, StringComparer.OrdinalIgnoreCase);
}
