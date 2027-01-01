using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dynastream.Fit;

namespace EdgeProfileEditor.Core;

public static class FitInspector
{
    private static readonly JsonSerializerOptions IndentedJsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    public static FitDocument DecodeDocument(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using var stream = new MemoryStream(bytes, writable: false);
        return DecodeDocument(stream);
    }

    public static FitDocument DecodeDocument(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var buffer = new MemoryStream();
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }
        stream.CopyTo(buffer);
        var byteLength = buffer.Length;

        var decoder = new Decode();
        buffer.Position = 0;
        var isFit = decoder.IsFIT(buffer);
        if (!isFit)
        {
            return new FitDocument([], byteLength, IsFit: false, IntegrityOk: false, HasFileId: false);
        }

        buffer.Position = 0;
        var integrityOk = decoder.CheckIntegrity(buffer);

        var messages = new List<Mesg>();
        decoder.MesgEvent += (_, e) =>
        {
            if (e.mesg is not null)
            {
                messages.Add(new Mesg(e.mesg));
            }
        };

        buffer.Position = 0;
        decoder.Read(buffer);

        var hasFileId = messages.Any(m => m.Num == MesgNum.FileId);
        return new FitDocument(messages, byteLength, IsFit: true, IntegrityOk: integrityOk, HasFileId: hasFileId);
    }

    public static FitInspectionResult Inspect(byte[] bytes, string? fileName = null)
    {
        var doc = DecodeDocument(bytes);
        return Inspect(doc, fileName);
    }

    public static FitInspectionResult Inspect(Stream stream, string? fileName = null)
    {
        var doc = DecodeDocument(stream);
        return Inspect(doc, fileName);
    }

    public static FitInspectionResult Inspect(FitDocument document, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var messageDtos = new List<FitMessageDto>(document.RawMessages.Count);
        ushort? fileType = null;
        ushort? manufacturer = null;
        ushort? product = null;
        uint? serialNumber = null;
        var unknownCount = 0;

        for (var i = 0; i < document.RawMessages.Count; i++)
        {
            var mesg = document.RawMessages[i];
            var name = string.IsNullOrWhiteSpace(mesg.Name) ? $"unknown_{mesg.Num}" : mesg.Name;
            if (name.StartsWith("unknown", StringComparison.OrdinalIgnoreCase))
            {
                unknownCount++;
            }

            if (mesg.Num == MesgNum.FileId && fileType is null)
            {
                fileType = TryReadUInt16(mesg, 0);
                manufacturer = TryReadUInt16(mesg, 1);
                product = TryReadUInt16(mesg, 2);
                serialNumber = TryReadUInt32(mesg, 3);
            }

            var fields = new List<FitFieldDto>(mesg.Fields.Count() + mesg.DeveloperFields.Count());
            foreach (var field in mesg.Fields)
            {
                fields.Add(MapField(field));
            }

            foreach (var devField in mesg.DeveloperFields)
            {
                fields.Add(MapDeveloperField(devField));
            }

            messageDtos.Add(new FitMessageDto(
                Index: i,
                GlobalMesgNum: mesg.Num,
                Name: name,
                LocalNum: mesg.LocalNum,
                Fields: fields));
        }

        return new FitInspectionResult(
            FileName: fileName,
            ByteLength: document.OriginalByteLength,
            IsFit: document.IsFit,
            IntegrityOk: document.IntegrityOk,
            HasFileId: document.HasFileId,
            FileType: fileType,
            Manufacturer: manufacturer,
            Product: product,
            SerialNumber: serialNumber,
            MessageCount: messageDtos.Count,
            UnknownMessageCount: unknownCount,
            Messages: messageDtos);
    }

    public static string ToJson(FitInspectionResult result, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(result);
        return JsonSerializer.Serialize(result, indented ? IndentedJsonOptions : CompactJsonOptions);
    }

    private static FitFieldDto MapField(Field field)
    {
        var count = field.GetNumValues();
        var values = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            values.Add(FormatValue(field.GetValue(i), field.Type));
        }

        var display = values.Count switch
        {
            0 => string.Empty,
            1 => values[0],
            _ => string.Join(", ", values)
        };

        var fieldName = string.IsNullOrWhiteSpace(field.Name) ? $"field_{field.Num}" : field.Name;
        return new FitFieldDto(
            FieldNum: field.Num,
            Name: fieldName,
            TypeName: GetFitTypeName(field.Type),
            DisplayValue: display,
            ValueCount: count,
            Values: values,
            IsDeveloperField: false,
            DeveloperDataIndex: null);
    }

    private static FitFieldDto MapDeveloperField(DeveloperField field)
    {
        var count = field.GetNumValues();
        var values = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            values.Add(FormatValue(field.GetValue(i), field.Type));
        }

        var display = values.Count switch
        {
            0 => string.Empty,
            1 => values[0],
            _ => string.Join(", ", values)
        };

        var fieldName = string.IsNullOrWhiteSpace(field.Name) ? $"dev_field_{field.Num}" : field.Name;
        return new FitFieldDto(
            FieldNum: field.Num,
            Name: fieldName,
            TypeName: GetFitTypeName(field.Type),
            DisplayValue: display,
            ValueCount: count,
            Values: values,
            IsDeveloperField: true,
            DeveloperDataIndex: field.DeveloperDataIndex);
    }

    private static string FormatValue(object? value, byte fitType)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value is byte[] bytes)
        {
            if (fitType == Fit.String)
            {
                return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
            }
            return BitConverter.ToString(bytes);
        }

        return value switch
        {
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }

    private static string GetFitTypeName(byte fitType) => fitType switch
    {
        Fit.Enum => "enum",
        Fit.SInt8 => "sint8",
        Fit.UInt8 => "uint8",
        Fit.SInt16 => "sint16",
        Fit.UInt16 => "uint16",
        Fit.SInt32 => "sint32",
        Fit.UInt32 => "uint32",
        Fit.String => "string",
        Fit.Float32 => "float32",
        Fit.Float64 => "float64",
        Fit.UInt8z => "uint8z",
        Fit.UInt16z => "uint16z",
        Fit.UInt32z => "uint32z",
        Fit.Byte => "byte",
        Fit.SInt64 => "sint64",
        Fit.UInt64 => "uint64",
        Fit.UInt64z => "uint64z",
        _ => $"0x{fitType:X2}"
    };

    private static ushort? TryReadUInt16(Mesg mesg, byte fieldNum)
    {
        var raw = mesg.GetFieldValue(fieldNum);
        if (raw is null) return null;
        try
        {
            return Convert.ToUInt16(raw, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static uint? TryReadUInt32(Mesg mesg, byte fieldNum)
    {
        var raw = mesg.GetFieldValue(fieldNum);
        if (raw is null) return null;
        try
        {
            return Convert.ToUInt32(raw, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }
}
