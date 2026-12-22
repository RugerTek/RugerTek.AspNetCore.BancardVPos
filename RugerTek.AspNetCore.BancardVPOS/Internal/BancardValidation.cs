namespace RugerTek.AspNetCore.BancardVPOS.Internal;

/// <summary>
/// Valida el pedido antes de mandarlo, con un mensaje que dice que corregir. Bancard contesta varios de estos
/// casos con un 500 sin explicacion o, peor, los acepta y despues falla en el iframe.
/// </summary>
internal static class BancardRequestValidation
{
    private const long MaxShopProcessId = 999_999_999_999_999; // 15 digitos, segun el manual.
    private const int MaxUrlLength = 255;
    private const int MaxAdditionalDataLength = 255;

    public static void Validate(BancardSingleBuyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateShopProcessId(request.ShopProcessId);
        ValidateAmount(request.Amount);
        ArgumentNullException.ThrowIfNull(request.Currency, nameof(request.Currency));
        if (request.Description is { Length: > BancardSingleBuyRequest.MaxDescriptionLength } description)
        {
            throw new ArgumentException(
                $"Description admite hasta {BancardSingleBuyRequest.MaxDescriptionLength} caracteres (manual de Bancard) y tiene {description.Length}: \"{description}\". Acortala.",
                nameof(request));
        }

        ValidateUrl(request.ReturnUrl, nameof(request.ReturnUrl));
        ValidateUrl(request.CancelUrl, nameof(request.CancelUrl));
        ValidateAdditionalData(request.AdditionalData);
    }

    public static void ValidateZimple(BancardSingleBuyRequest request, string phoneNumber)
    {
        Validate(request);
        if (!string.IsNullOrEmpty(request.AdditionalData))
        {
            throw new ArgumentException(
                "Con Zimple, AdditionalData tiene que ir vacio: Bancard usa ese campo para el celular.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            throw new ArgumentException("Falta el celular con Zimple (p. ej. 0981123456).", nameof(phoneNumber));
        }
    }

    public static void Validate(BancardCardsNewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePositive(request.CardId, nameof(request.CardId));
        ValidatePositive(request.UserId, nameof(request.UserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserCellPhone, nameof(request.UserCellPhone));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserMail, nameof(request.UserMail));
        ValidateUrl(request.ReturnUrl, nameof(request.ReturnUrl));
    }

    public static void Validate(BancardChargeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateShopProcessId(request.ShopProcessId);
        ValidateAmount(request.Amount);
        ArgumentNullException.ThrowIfNull(request.Currency, nameof(request.Currency));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.AliasToken, nameof(request.AliasToken));
        if (request.NumberOfPayments < 1)
        {
            throw new ArgumentException("NumberOfPayments tiene que ser 1 o mas.", nameof(request));
        }

        ValidateAdditionalData(request.AdditionalData);
    }

    public static void ValidateShopProcessId(long shopProcessId)
    {
        if (shopProcessId is < 1 or > MaxShopProcessId)
        {
            throw new ArgumentOutOfRangeException(
                nameof(shopProcessId),
                shopProcessId,
                "shop_process_id tiene que estar entre 1 y 999999999999999 (hasta 15 digitos, manual de Bancard).");
        }
    }

    public static void ValidatePositive(long value, string name)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} tiene que ser mayor a 0.");
        }
    }

    private static void ValidateAdditionalData(string? additionalData)
    {
        if (additionalData is { Length: > MaxAdditionalDataLength })
        {
            throw new ArgumentException(
                $"AdditionalData admite hasta {MaxAdditionalDataLength} caracteres y tiene {additionalData.Length}.", nameof(additionalData));
        }
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "El monto tiene que ser mayor a 0.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentException(
                $"El monto {amount} tiene mas de 2 decimales; Bancard lo firma con 2 y el redondeo cambiaria lo que se cobra. Redondealo antes.",
                nameof(amount));
        }
    }

    private static void ValidateUrl(Uri? url, string name)
    {
        if (url is null)
        {
            throw new ArgumentNullException(name, $"Falta {name}. Bancard la exige aunque el manual la marque opcional.");
        }

        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"{name} tiene que ser una URL absoluta http o https: \"{url}\".", name);
        }

        if (url.AbsoluteUri.Length > MaxUrlLength)
        {
            throw new ArgumentException($"{name} admite hasta {MaxUrlLength} caracteres y tiene {url.AbsoluteUri.Length}.", name);
        }
    }
}
