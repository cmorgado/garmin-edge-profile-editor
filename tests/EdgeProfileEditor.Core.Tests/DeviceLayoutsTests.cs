using System.Text.Json;
using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Core.Tests;

public class DeviceLayoutsTests
{
    private static List<DeviceProfileDefinition> LoadGeneratedDeviceLayouts()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "EdgeProfileEditor.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var jsonPath = Path.Combine(dir!.FullName, "src", "EdgeProfileEditor.Web", "wwwroot", "data", "device-layouts.json");
        Assert.True(File.Exists(jsonPath), $"Expected generated file at {jsonPath}");

        var devices = JsonSerializer.Deserialize<List<DeviceProfileDefinition>>(File.ReadAllText(jsonPath));
        Assert.NotNull(devices);
        return devices!;
    }

    [Fact]
    public void GeneratedDeviceLayouts_ContainsAll18DevicesAndExactEdge830Geometry()
    {
        var devices = LoadGeneratedDeviceLayouts();
        Assert.Equal(18, devices.Count);

        var edge830 = devices.Single(d => d.DeviceId == "edge830");
        Assert.Equal("x30", edge830.Generation);
        Assert.Equal(246, edge830.ScreenWidth);
        Assert.Equal(322, edge830.ScreenHeight);
        Assert.Equal(15, edge830.Templates.Count);

        // 6 Fields A: 5 rows, slots 0..3 full, slots 4..5 half
        var sixA = edge830.Templates.Single(t => t.TemplateId == "6-field-a");
        Assert.Equal("1fr 1fr", sixA.GridColumns);
        Assert.Equal("1fr 1fr 1fr 1fr 1fr", sixA.GridRows);
        Assert.Equal(6, sixA.Slots.Count);
        Assert.All(sixA.Slots.Take(4), s => Assert.Equal("full", s.Size));
        Assert.All(sixA.Slots.Skip(4), s => Assert.Equal("half", s.Size));

        // 6 Fields B: 4 rows, row 2 is 2x height (hero), first & last rows 2 cols
        var sixB = edge830.Templates.Single(t => t.TemplateId == "6-field-b");
        Assert.Equal("1fr 1fr", sixB.GridColumns);
        Assert.Equal("1fr 2fr 1fr 1fr", sixB.GridRows);
        Assert.Equal(6, sixB.Slots.Count);
        Assert.Equal("half", sixB.Slots[0].Size);
        Assert.Equal("half", sixB.Slots[1].Size);
        Assert.Equal("full", sixB.Slots[2].Size);
        Assert.True(sixB.Slots[2].IsHero);
        Assert.Equal("full", sixB.Slots[3].Size);
        Assert.Equal("half", sixB.Slots[4].Size);
        Assert.Equal("half", sixB.Slots[5].Size);
    }

    [Fact]
    public void Validator_AllowsGraphFieldInFullSlotsOfEdge830SixFieldLayouts()
    {
        var devices = LoadGeneratedDeviceLayouts();
        var edge830 = devices.Single(d => d.DeviceId == "edge830");
        var templatesById = edge830.Templates.ToDictionary(t => t.TemplateId);

        var fields = new Dictionary<int, DataFieldDefinition>
        {
            [9001] = new() { Id = 9001, Name = "Power Graph", Category = "Graphs", IsGraph = true, MinSlotSize = "full" }
        };

        var screenA = new EditorScreen
        {
            Name = "6A",
            TemplateId = "6-field-a",
            SlotFieldIds = new Dictionary<int, int?> { [0] = 9001, [4] = 9001 }
        };

        var warnings = EditorValidator.ValidateScreens([screenA], templatesById, fields, "x30");
        // Slot 0 is full (OK), Slot 4 is half (WARNING)
        Assert.Single(warnings);
        Assert.Equal(4, warnings[0].SlotIndex);
    }
}
