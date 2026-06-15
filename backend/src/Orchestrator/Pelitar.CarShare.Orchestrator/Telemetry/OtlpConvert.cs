using Google.Protobuf;
using OpenTelemetry.Proto.Common.V1;
using OpenTelemetry.Proto.Resource.V1;

namespace Pelitar.CarShare.Orchestrator.Telemetry;

internal static class OtlpConvert
{
    public const string RequestIdKey = "request.id";

    public static string Hex(ByteString bytes) => Convert.ToHexStringLower(bytes.Span);

    public static double NanosToMs(ulong unixNano) => unixNano / 1_000_000.0;

    public static string ServiceName(Resource? resource)
        => Attribute(resource?.Attributes, "service.name") ?? "unknown";

    public static string? Attribute(IEnumerable<KeyValue>? attributes, string key)
    {
        if (attributes is null) return null;
        foreach (var kv in attributes)
            if (kv.Key == key)
                return Stringify(kv.Value);
        return null;
    }

    public static Dictionary<string, string> ToDictionary(IEnumerable<KeyValue> attributes)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in attributes)
            result[kv.Key] = Stringify(kv.Value);
        return result;
    }

    public static string Stringify(AnyValue? value) => value?.ValueCase switch
    {
        AnyValue.ValueOneofCase.StringValue => value.StringValue,
        AnyValue.ValueOneofCase.BoolValue => value.BoolValue.ToString(),
        AnyValue.ValueOneofCase.IntValue => value.IntValue.ToString(),
        AnyValue.ValueOneofCase.DoubleValue => value.DoubleValue.ToString(),
        AnyValue.ValueOneofCase.BytesValue => Convert.ToHexStringLower(value.BytesValue.Span),
        AnyValue.ValueOneofCase.ArrayValue => string.Join(",", value.ArrayValue.Values.Select(Stringify)),
        AnyValue.ValueOneofCase.KvlistValue => string.Join(",", value.KvlistValue.Values.Select(kv => $"{kv.Key}={Stringify(kv.Value)}")),
        _ => string.Empty,
    };
}
