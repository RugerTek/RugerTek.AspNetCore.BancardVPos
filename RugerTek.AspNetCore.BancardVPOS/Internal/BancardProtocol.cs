using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RugerTek.AspNetCore.BancardVPOS.Internal;

internal static class BancardUrls
{
    private static readonly Uri Production = new("https://vpos.infonet.com.py/");
    private static readonly Uri Staging = new("https://vpos.infonet.com.py:8888/");

    public static Uri ApiBase(BancardEnvironment environment) => environment switch
    {
        BancardEnvironment.Production => Production,
        BancardEnvironment.Staging => Staging,
        _ => throw new InvalidOperationException("Bancard: Environment no configurado (Staging o Production).")
    };

    public static Uri CheckoutScript(BancardEnvironment environment) =>
        new(ApiBase(environment), "checkout/javascript/dist/bancard-checkout-4.0.0.js");
}

/// <summary>
/// Montos como los quiere Bancard: dos decimales y punto, sin importar la cultura del servidor. Con la cultura
/// de un servidor en espanol saldria "10000,00" y Bancard contesta 500 (medido en staging).
/// </summary>
internal static class BancardFormat
{
    public static string Amount(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);

    public static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Firmas md5 del manual, escritas en el mismo orden que el manual. Los ids se formatean con la cultura invariante
/// (ver <see cref="Md5"/>).
/// </summary>
internal static class BancardTokens
{
    public static string SingleBuy(string privateKey, long shopProcessId, string amount, string currency) =>
        Md5($"{privateKey}{shopProcessId}{amount}{currency}");

    public static string Confirm(string privateKey, long shopProcessId, string amount, string currency) =>
        Md5($"{privateKey}{shopProcessId}confirm{amount}{currency}");

    public static string GetConfirmation(string privateKey, long shopProcessId) =>
        Md5($"{privateKey}{shopProcessId}get_confirmation");

    public static string Rollback(string privateKey, long shopProcessId) =>
        Md5($"{privateKey}{shopProcessId}rollback0.00");

    public static string CardsNew(string privateKey, long cardId, long userId) =>
        Md5($"{privateKey}{cardId}{userId}request_new_card");

    public static string UserCards(string privateKey, long userId) =>
        Md5($"{privateKey}{userId}request_user_cards");

    public static string Charge(string privateKey, long shopProcessId, string amount, string currency, string aliasToken) =>
        Md5($"{privateKey}{shopProcessId}charge{amount}{currency}{aliasToken}");

    public static string DeleteCard(string privateKey, long userId, string aliasToken) =>
        Md5($"{privateKey}delete_card{userId}{aliasToken}");

    /// <summary>
    /// Firma del aviso de confirmacion. Bancard firma el monto tal como lo manda, y a veces lo manda como numero
    /// (<c>10100</c> en vez de <c>"10100.00"</c>): se prueba normalizado y, si viajo distinto, tal cual.
    /// </summary>
    public static bool MatchesConfirm(string privateKey, long shopProcessId, string rawAmount, decimal amount, string currency, string received)
    {
        var normalized = BancardFormat.Amount(amount);
        return Matches(Confirm(privateKey, shopProcessId, normalized, currency), received)
            || (rawAmount != normalized && Matches(Confirm(privateKey, shopProcessId, rawAmount, currency), received));
    }

    /// <summary>Comparacion en tiempo constante, para no dejar adivinar la firma midiendo cuanto tarda.</summary>
    public static bool Matches(string expected, string? received)
    {
        if (received is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(received.Trim().ToLowerInvariant()));
    }

    // MD5 lo impone el protocolo de Bancard; no es una eleccion nuestra. Invariante: con otra cultura un id podria
    // salir con otro signo o digitos y la firma no coincidiria.
#pragma warning disable CA5351
    private static string Md5(FormattableString value) =>
        Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(value.ToString(CultureInfo.InvariantCulture))));
#pragma warning restore CA5351
}
