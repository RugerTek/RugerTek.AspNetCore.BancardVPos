using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RugerTek.AspNetCore.BancardVPOS.Internal;

internal static class BancardMapper
{
    public static BancardMessage ToMessage(MessageDto dto) =>
        new(dto.Key?.Trim() ?? "", dto.Level, dto.Description);

    /// <param name="dto">El detalle tal como llego.</param>
    /// <param name="fallbackShopProcessId">El id del pedido, por si Bancard no lo devuelve.</param>
    public static BancardConfirmation ToConfirmation(ConfirmationDto dto, long fallbackShopProcessId)
    {
        var response = dto.Response?.Trim() ?? "";
        var responseCode = dto.ResponseCode?.Trim();
        return new BancardConfirmation
        {
            ShopProcessId = TryParseLong(dto.ShopProcessId, out var id) ? id : fallbackShopProcessId,
            IsApproved = string.Equals(response, "S", StringComparison.OrdinalIgnoreCase) && responseCode == "00",
            Response = response,
            ResponseCode = responseCode,
            ResponseDescription = dto.ResponseDescription,
            ResponseDetails = dto.ResponseDetails,
            ExtendedResponseDescription = dto.ExtendedResponseDescription,
            Amount = TryParseDecimal(dto.Amount, out var amount) ? amount : 0m,
            Currency = dto.Currency ?? "",
            AuthorizationNumber = dto.AuthorizationNumber,
            SecurityInformation = dto.SecurityInformation is { } security
                ? new BancardSecurityInformation
                {
                    CardSource = security.CardSource,
                    CustomerIp = security.CustomerIp,
                    CardCountry = security.CardCountry,
                    Version = security.Version,
                    RiskIndex = TryParseInt(security.RiskIndex, out var risk) ? risk : null
                }
                : null,
            ExtraAttributes = dto.ExtraAttributes is { } extra
                ? new BancardExtraAttributes
                {
                    PaymentCardType = extra.PaymentCardType,
                    PaymentCardBrand = extra.PaymentCardBrand,
                    PaymentMaskedCardNumber = extra.PaymentMaskedCardNumber,
                    PaymentOrigin = extra.PaymentOrigin
                }
                : null
        };
    }

    public static BancardCard ToCard(CardDto dto) => new()
    {
        AliasToken = dto.AliasToken ?? "",
        CardMaskedNumber = dto.CardMaskedNumber,
        ExpirationDate = dto.ExpirationDate,
        CardBrand = dto.CardBrand,
        CardId = TryParseLong(dto.CardId, out var cardId) ? cardId : 0,
        CardType = dto.CardType
    };

    // NumberStyles.Integer y Number ya aceptan espacios alrededor.
    public static bool TryParseInt([NotNullWhen(true)] string? value, out int result) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

    public static bool TryParseLong([NotNullWhen(true)] string? value, out long result) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

    public static bool TryParseDecimal([NotNullWhen(true)] string? value, out decimal result) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
}
