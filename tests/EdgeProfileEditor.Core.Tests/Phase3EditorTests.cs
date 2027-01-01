using EdgeProfileEditor.Core;

namespace EdgeProfileEditor.Core.Tests;

public class Phase3EditorTests
{
    [Fact]
    public void Validator_FlagsGraphFieldInHalfWidthSlot()
    {
        var templates = new Dictionary<string, ScreenTemplateDefinition>
        {
            ["4-field-a"] = new()
            {
                TemplateId = "4-field-a",
                Name = "4 Fields (Layout A)",
                GridColumns = "1fr 1fr",
                Slots =
                [
                    new() { SlotIndex = 0, Size = "full", GridColumn = "1 / span 2" },
                    new() { SlotIndex = 1, Size = "half" },
                    new() { SlotIndex = 2, Size = "half" },
                    new() { SlotIndex = 3, Size = "full", GridColumn = "1 / span 2" }
                ]
            }
        };

        var fields = new Dictionary<int, DataFieldDefinition>
        {
            [1001] = new() { Id = 1001, Name = "Speed", Category = "Speed", IsGraph = false, MinSlotSize = "half" },
            [9001] = new() { Id = 9001, Name = "Power Graph", Category = "Graphs", IsGraph = true, MinSlotSize = "full" }
        };

        var screens = new List<EditorScreen>
        {
            new()
            {
                Name = "Main",
                TemplateId = "4-field-a",
                SlotFieldIds = new Dictionary<int, int?>
                {
                    [0] = 9001, // OK: full slot
                    [1] = 1001, // OK: regular field in half slot
                    [2] = 9001  // WARNING: graph in half slot
                }
            }
        };

        var warnings = EditorValidator.ValidateScreens(screens, templates, fields);

        Assert.Single(warnings);
        Assert.Equal(2, warnings[0].SlotIndex);
        Assert.Equal("Power Graph", warnings[0].FieldName);
    }

    [Fact]
    public void Validator_FlagsFieldUnsupportedOnSelectedGeneration()
    {
        var templates = new Dictionary<string, ScreenTemplateDefinition>
        {
            ["2-field"] = new()
            {
                TemplateId = "2-field",
                Name = "2 Fields",
                GridColumns = "1fr",
                Slots =
                [
                    new() { SlotIndex = 0, Size = "full" },
                    new() { SlotIndex = 1, Size = "full" }
                ]
            }
        };

        var fields = new Dictionary<int, DataFieldDefinition>
        {
            [1001] = new() { Id = 1001, Name = "Speed", SupportedGenerations = ["x30", "x40", "x50"] },
            [13001] = new() { Id = 13001, Name = "Real-Time Stamina", SupportedGenerations = ["x40", "x50"] }
        };

        var screens = new List<EditorScreen>
        {
            new()
            {
                Name = "Main",
                TemplateId = "2-field",
                SlotFieldIds = new Dictionary<int, int?>
                {
                    [0] = 1001,
                    [1] = 13001
                }
            }
        };

        Assert.Single(EditorValidator.ValidateScreens(screens, templates, fields, "x30"));
        Assert.Empty(EditorValidator.ValidateScreens(screens, templates, fields, "x40"));
        Assert.Empty(EditorValidator.ValidateScreens(screens, templates, fields, "x50"));
    }
}
