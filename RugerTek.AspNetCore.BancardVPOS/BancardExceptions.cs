using System.Net;

namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>
/// Bancard rechazo un pedido con un error que no es un estado de negocio: credenciales, firma, validacion o un
/// problema de Bancard. <see cref="Key"/> trae la clave de Bancard (p. ej. <c>InvalidTokenError</c>).
/// </summary>
public class BancardApiException : Exception
{
    /// <summary>Crea la excepcion.</summary>
    public BancardApiException(string message, HttpStatusCode statusCode, BancardMessage? bancardMessage, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        BancardMessage = bancardMessage;
    }

    /// <summary>
    /// Codigo HTTP. Bancard contesta los errores con 403, 404, 422 o 500 y un JSON; no hay que tratarlos como
    /// fallas de red.
    /// </summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>El primer mensaje de Bancard, si vino.</summary>
    public BancardMessage? BancardMessage { get; }

    /// <summary>
    /// Clave de Bancard. Las mas comunes: <c>InvalidTokenError</c> (clave privada equivocada o de otro
    /// ambiente), <c>InvalidPublicKeyError</c>, <c>InvalidOperationError</c> (dato invalido; la descripcion dice
    /// cual, p. ej. "Shop process has already been taken"), <c>PosCommunicationError</c> (reintentar mas tarde).
    /// </summary>
    public string? Key => BancardMessage?.Key;
}

/// <summary>
/// Bancard devolvio algo que no es su JSON. Ya paso con el firewall de Bancard, que contesta una pagina HTML
/// "Request Rejected" con HTTP 200 (lo dispara, por ejemplo, el User-Agent de algunas librerias).
/// </summary>
public sealed class BancardUnexpectedResponseException : BancardApiException
{
    /// <summary>Crea la excepcion.</summary>
    public BancardUnexpectedResponseException(string message, HttpStatusCode statusCode, string responseSnippet, Exception? innerException = null)
        : base(message, statusCode, bancardMessage: null, innerException)
    {
        ResponseSnippet = responseSnippet;
    }

    /// <summary>El comienzo de la respuesta, para el log.</summary>
    public string ResponseSnippet { get; }
}
