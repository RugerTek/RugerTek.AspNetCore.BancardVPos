using System.Text.Json;
using RugerTek.AspNetCore.BancardVPOS.Internal;

namespace RugerTek.AspNetCore.BancardVPOS.Testing;

/// <summary>
/// Arma avisos de confirmacion firmados como los manda Bancard, para probar el endpoint que los recibe sin
/// pagar en el iframe (tests, o un POST a mano contra el endpoint local).
/// </summary>
public static class BancardTestNotices
{
    /// <summary>Body de un aviso aprobado (<c>response</c> S, <c>response_code</c> 00).</summary>
    /// <param name="privateKey">La misma clave privada que usa la aplicacion, para que la firma valide.</param>
    /// <param name="shopProcessId">El numero de intento.</param>
    /// <param name="amount">El monto cobrado.</param>
    /// <param name="currency">Moneda; por defecto <c>PYG</c>.</param>
    public static string Approved(string privateKey, long shopProcessId, decimal amount, string currency = "PYG") =>
        Build(privateKey, shopProcessId, amount, currency, "S", "00", "Transaccion aprobada", "123456");

    /// <summary>Body de un aviso rechazado (por defecto <c>51</c>, fondos insuficientes).</summary>
    /// <param name="privateKey">La misma clave privada que usa la aplicacion.</param>
    /// <param name="shopProcessId">El numero de intento.</param>
    /// <param name="amount">El monto del intento.</param>
    /// <param name="responseCode">Codigo de rechazo.</param>
    /// <param name="currency">Moneda; por defecto <c>PYG</c>.</param>
    public static string Rejected(string privateKey, long shopProcessId, decimal amount, string responseCode = "51", string currency = "PYG") =>
        Build(privateKey, shopProcessId, amount, currency, "N", responseCode, "Insuficiencia de fondos", authorizationNumber: null);

    private static string Build(
        string privateKey,
        long shopProcessId,
        decimal amount,
        string currency,
        string response,
        string responseCode,
        string responseDescription,
        string? authorizationNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(privateKey);
        var formattedAmount = BancardFormat.Amount(amount);
        var notice = new Dictionary<string, object>
        {
            ["operation"] = new Dictionary<string, object?>
            {
                ["token"] = BancardTokens.Confirm(privateKey, shopProcessId, formattedAmount, currency),
                // Como texto, igual que en el ejemplo del manual.
                ["shop_process_id"] = BancardFormat.Id(shopProcessId),
                ["response"] = response,
                ["response_details"] = "Procesado Satisfactoriamente",
                ["amount"] = formattedAmount,
                ["currency"] = currency,
                ["authorization_number"] = authorizationNumber,
                ["response_code"] = responseCode,
                ["response_description"] = responseDescription,
                ["extended_response_description"] = null,
                ["security_information"] = new Dictionary<string, object>
                {
                    ["customer_ip"] = "127.0.0.1",
                    ["card_source"] = "L",
                    ["card_country"] = "PARAGUAY",
                    ["version"] = "0.3",
                    ["risk_index"] = "0"
                }
            }
        };

        return JsonSerializer.Serialize(notice);
    }
}
