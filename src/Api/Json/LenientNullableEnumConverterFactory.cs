using System.Text.Json;
using System.Text.Json.Serialization;

namespace RequestsSystem.Api.Json;

/// <summary>
/// Reads a nullable enum (in this API: <c>newStatus</c> in the status-change bodies) without
/// failing on a value it does not know (Q33). An unknown name such as "Foo", or a value of the
/// wrong JSON type, becomes null, so Core's own validation answers it with the same clear 400
/// as a missing or out-of-range status, instead of the framework's raw JSON error, which names
/// internal types. Known names (any case) and numbers are read as before; writing is unchanged.
/// Only for the enum types passed in: other enums keep the standard converter, so the OpenAPI
/// document still lists their values (a custom converter hides them there).
/// </summary>
internal sealed class LenientNullableEnumConverterFactory(params Type[] enumTypes) : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        Nullable.GetUnderlyingType(typeToConvert) is { IsEnum: true } enumType && enumTypes.Contains(enumType);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(LenientConverter<>).MakeGenericType(Nullable.GetUnderlyingType(typeToConvert)!))!;

    private sealed class LenientConverter<TEnum> : JsonConverter<TEnum?>
        where TEnum : struct, Enum
    {
        public override bool HandleNull => true;

        public override TEnum? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    // Defined names only (any case); not "1" or "New,Waiting", which Enum.TryParse would take.
                    var name = reader.GetString();
                    var match = Array.Find(Enum.GetNames<TEnum>(), n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                    return match is null ? null : Enum.Parse<TEnum>(match);
                case JsonTokenType.Number:
                    // Range is Core's job (e.g. 99 gets the same message as "Foo").
                    return reader.TryGetInt32(out var number) ? (TEnum)Enum.ToObject(typeof(TEnum), number) : null;
                case JsonTokenType.StartObject:
                case JsonTokenType.StartArray:
                    // Move to the matching end token. Not reader.Skip(): it throws while the body is
                    // still streaming (not the final block), although the serializer has already
                    // buffered this whole value for the converter.
                    var depth = reader.CurrentDepth;
                    while (reader.Read() && reader.CurrentDepth > depth)
                    {
                    }

                    return null;
                default:
                    return null;
            }
        }

        public override void Write(Utf8JsonWriter writer, TEnum? value, JsonSerializerOptions options)
        {
            if (value is { } enumValue)
            {
                writer.WriteStringValue(enumValue.ToString());
            }
            else
            {
                writer.WriteNullValue();
            }
        }
    }
}
