using System.Text.Json.Serialization;

namespace RugerTek.AspNetCore.BancardVPOS.Internal;

// Pedidos: tipados como los documenta el manual (montos como texto con punto, ids como numero).

internal sealed class RequestEnvelope
{
    [JsonPropertyName("public_key")] public required string PublicKey { get; init; }

    // object: se serializa con el tipo real de la operacion.
    [JsonPropertyName("operation")] public required object Operation { get; init; }

    // Solo la consulta lo manda aca (ver GetConfirmationAsync); null no se escribe.
    [JsonPropertyName("extra_response_attributes")] public string[]? ExtraResponseAttributes { get; init; }
}

internal sealed class SingleBuyOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
    [JsonPropertyName("shop_process_id")] public required long ShopProcessId { get; init; }
    [JsonPropertyName("amount")] public required string Amount { get; init; }
    [JsonPropertyName("currency")] public required string Currency { get; init; }
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("return_url")] public required string ReturnUrl { get; init; }
    [JsonPropertyName("cancel_url")] public required string CancelUrl { get; init; }
    [JsonPropertyName("additional_data")] public string? AdditionalData { get; init; }
    [JsonPropertyName("zimple")] public string? Zimple { get; init; }
    [JsonPropertyName("extra_response_attributes")] public string[]? ExtraResponseAttributes { get; init; }
}

internal sealed class ShopProcessOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
    [JsonPropertyName("shop_process_id")] public required long ShopProcessId { get; init; }
    [JsonPropertyName("extra_response_attributes")] public string[]? ExtraResponseAttributes { get; init; }
}

internal sealed class CardsNewOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
    [JsonPropertyName("card_id")] public required long CardId { get; init; }
    [JsonPropertyName("user_id")] public required long UserId { get; init; }
    [JsonPropertyName("user_cell_phone")] public required string UserCellPhone { get; init; }
    [JsonPropertyName("user_mail")] public required string UserMail { get; init; }
    [JsonPropertyName("return_url")] public required string ReturnUrl { get; init; }
}

internal sealed class TokenOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
}

internal sealed class DeleteCardOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
    [JsonPropertyName("alias_token")] public required string AliasToken { get; init; }
}

internal sealed class ChargeOperation
{
    [JsonPropertyName("token")] public required string Token { get; init; }
    [JsonPropertyName("shop_process_id")] public required long ShopProcessId { get; init; }
    [JsonPropertyName("amount")] public required string Amount { get; init; }
    [JsonPropertyName("currency")] public required string Currency { get; init; }
    [JsonPropertyName("number_of_payments")] public required int NumberOfPayments { get; init; }
    [JsonPropertyName("alias_token")] public required string AliasToken { get; init; }
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("additional_data")] public string? AdditionalData { get; init; }
}

// Respuestas: todo texto (ver BancardJson.Options) y se convierte en BancardMapper.

internal class ResponseDto
{
    [JsonPropertyName("status")] public string? Status { get; init; }
    [JsonPropertyName("messages")] public List<MessageDto>? Messages { get; init; }

    public bool IsSuccess => string.Equals(Status, "success", StringComparison.OrdinalIgnoreCase);
}

internal sealed class MessageDto
{
    [JsonPropertyName("key")] public string? Key { get; init; }
    [JsonPropertyName("level")] public string? Level { get; init; }
    [JsonPropertyName("dsc")] public string? Description { get; init; }
}

internal sealed class ProcessResponseDto : ResponseDto
{
    [JsonPropertyName("process_id")] public string? ProcessId { get; init; }
}

internal sealed class ConfirmationResponseDto : ResponseDto
{
    [JsonPropertyName("confirmation")] public ConfirmationDto? Confirmation { get; init; }
}

internal sealed class UserCardsResponseDto : ResponseDto
{
    [JsonPropertyName("cards")] public List<CardDto>? Cards { get; init; }
}

/// <summary>El manual muestra la respuesta del charge en "operation"; la 1.x la leia de "confirmation". Se aceptan las dos.</summary>
internal sealed class ChargeResponseDto : ResponseDto
{
    [JsonPropertyName("operation")] public ConfirmationDto? Operation { get; init; }
    [JsonPropertyName("confirmation")] public ConfirmationDto? Confirmation { get; init; }
}

internal sealed class NoticeDto
{
    [JsonPropertyName("operation")] public ConfirmationDto? Operation { get; init; }
}

internal sealed class ConfirmationDto
{
    [JsonPropertyName("token")] public string? Token { get; init; }
    [JsonPropertyName("shop_process_id")] public string? ShopProcessId { get; init; }
    [JsonPropertyName("process_id")] public string? ProcessId { get; init; }
    [JsonPropertyName("response")] public string? Response { get; init; }
    [JsonPropertyName("response_details")] public string? ResponseDetails { get; init; }
    [JsonPropertyName("amount")] public string? Amount { get; init; }
    [JsonPropertyName("currency")] public string? Currency { get; init; }
    [JsonPropertyName("authorization_number")] public string? AuthorizationNumber { get; init; }
    [JsonPropertyName("response_code")] public string? ResponseCode { get; init; }
    [JsonPropertyName("response_description")] public string? ResponseDescription { get; init; }
    [JsonPropertyName("extended_response_description")] public string? ExtendedResponseDescription { get; init; }
    [JsonPropertyName("security_information")] public SecurityInformationDto? SecurityInformation { get; init; }
    [JsonPropertyName("extra_attributes")] public ExtraAttributesDto? ExtraAttributes { get; init; }
}

internal sealed class SecurityInformationDto
{
    [JsonPropertyName("card_source")] public string? CardSource { get; init; }
    [JsonPropertyName("customer_ip")] public string? CustomerIp { get; init; }
    [JsonPropertyName("card_country")] public string? CardCountry { get; init; }
    [JsonPropertyName("version")] public string? Version { get; init; }
    [JsonPropertyName("risk_index")] public string? RiskIndex { get; init; }
}

internal sealed class ExtraAttributesDto
{
    [JsonPropertyName("payment_card_type")] public string? PaymentCardType { get; init; }
    [JsonPropertyName("payment_card_brand")] public string? PaymentCardBrand { get; init; }
    [JsonPropertyName("payment_masked_card_number")] public string? PaymentMaskedCardNumber { get; init; }
    [JsonPropertyName("payment_origin")] public string? PaymentOrigin { get; init; }
}

internal sealed class CardDto
{
    [JsonPropertyName("alias_token")] public string? AliasToken { get; init; }
    [JsonPropertyName("card_masked_number")] public string? CardMaskedNumber { get; init; }
    [JsonPropertyName("expiration_date")] public string? ExpirationDate { get; init; }
    [JsonPropertyName("card_brand")] public string? CardBrand { get; init; }
    [JsonPropertyName("card_id")] public string? CardId { get; init; }
    [JsonPropertyName("card_type")] public string? CardType { get; init; }
}
