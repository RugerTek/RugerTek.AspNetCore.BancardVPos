using System.Buffers;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RugerTek.AspNetCore.BancardVPOS.Internal;

internal static class BancardJson
{
    /// <summary>
    /// Una sola instancia (crearla por llamada tira la cache de metadatos). Tolerante a proposito: Bancard manda
    /// el mismo dato a veces como texto y a veces como numero (el manual muestra <c>"shop_process_id": "12313"</c>
    /// y <c>"amount": 10100</c>), asi que los DTO de respuesta son todos texto (<see cref="LenientStringConverter"/>)
    /// y se convierten al mapear.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new LenientStringConverter() }
    };

    private const int SnippetLength = 300;

    /// <summary>
    /// Lee la respuesta de Bancard sin confiar en el codigo HTTP: los errores vienen con 403/404/422/500 y un
    /// JSON valido, y el firewall contesta HTML con un 200.
    /// </summary>
    public static T ReadResponse<T>(string operation, HttpStatusCode statusCode, string body) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Options) ?? throw Unexpected(operation, statusCode, body, inner: null);
        }
        catch (JsonException exception)
        {
            throw Unexpected(operation, statusCode, body, exception);
        }
    }

    private static BancardUnexpectedResponseException Unexpected(string operation, HttpStatusCode statusCode, string body, Exception? inner)
    {
        var snippet = body.Length <= SnippetLength ? body : body[..SnippetLength];
        return new BancardUnexpectedResponseException(
            $"Bancard devolvio algo que no es su JSON en {operation} (HTTP {(int)statusCode}). " +
            $"Si es una pagina HTML \"Request Rejected\", es el firewall de Bancard. Comienzo de la respuesta: {snippet}",
            statusCode,
            snippet,
            inner);
    }
}

/// <summary>Lee como texto un valor que puede venir como texto, numero o booleano.</summary>
internal sealed class LenientStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => Encoding.UTF8.GetString(reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan),
            JsonTokenType.True => "true",
            JsonTokenType.False => "false",
            _ => throw new JsonException($"Se esperaba texto o numero y llego {reader.TokenType}.")
        };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
