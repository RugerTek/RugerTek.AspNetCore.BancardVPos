using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace RugerTek.AspNetCore.BancardVPOS.Internal;

internal sealed class BancardVPosClient : IBancardVPos
{
    private const string ApiPath = "vpos/api/0.3/";

    // Se piden siempre: el tipo de tarjeta es lo unico que permite estimar la comision, que Bancard no informa.
    private static readonly string[] SingleBuyExtraAttributes =
        ["payment_card_type", "payment_card_brand", "payment_masked_card_number", "payment_origin"];

    private static readonly string[] ConfirmationExtraAttributes = ["confirmation.extra_attributes"];

    private static readonly BancardConfirmationNotice Malformed = new(BancardNoticeStatus.Malformed, Confirmation: null);

    private readonly HttpClient _http;
    private readonly BancardVPosOptions _options;

    public BancardVPosClient(HttpClient http, IOptions<BancardVPosOptions> options)
    {
        _http = http;
        _options = options.Value;
        CheckoutScriptUrl = BancardUrls.CheckoutScript(_options.Environment);
    }

    public Uri CheckoutScriptUrl { get; }

    public Task<BancardProcess> SingleBuyAsync(BancardSingleBuyRequest request, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.Validate(request);
        return StartSingleBuyAsync(request, request.AdditionalData, zimple: false, cancellationToken);
    }

    public Task<BancardProcess> ZimpleSingleBuyAsync(
        BancardSingleBuyRequest request,
        string phoneNumber,
        CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.ValidateZimple(request, phoneNumber);
        return StartSingleBuyAsync(request, phoneNumber.Trim(), zimple: true, cancellationToken);
    }

    private Task<BancardProcess> StartSingleBuyAsync(
        BancardSingleBuyRequest request,
        string? additionalData,
        bool zimple,
        CancellationToken cancellationToken)
    {
        var amount = BancardFormat.Amount(request.Amount);
        var currency = request.Currency.Value;
        var operation = new SingleBuyOperation
        {
            Token = BancardTokens.SingleBuy(_options.PrivateKey, request.ShopProcessId, amount, currency),
            ShopProcessId = request.ShopProcessId,
            Amount = amount,
            Currency = currency,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description,
            ReturnUrl = request.ReturnUrl.AbsoluteUri,
            CancelUrl = request.CancelUrl.AbsoluteUri,
            AdditionalData = additionalData,
            Zimple = zimple ? "S" : null,
            ExtraResponseAttributes = SingleBuyExtraAttributes
        };

        return OpenProcessAsync("single_buy", operation, cancellationToken);
    }

    public async Task<BancardConfirmationResult> GetConfirmationAsync(long shopProcessId, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.ValidateShopProcessId(shopProcessId);
        const string path = "single_buy/confirmations";
        var operation = new ShopProcessOperation
        {
            Token = BancardTokens.GetConfirmation(_options.PrivateKey, shopProcessId),
            ShopProcessId = shopProcessId,
            // El manual lo muestra dentro de "operation" en el ejemplo y al lado en la tabla: va en los dos.
            ExtraResponseAttributes = ConfirmationExtraAttributes
        };

        var (status, response) = await SendAsync<ConfirmationResponseDto>(
            HttpMethod.Post, path, operation, ConfirmationExtraAttributes, cancellationToken);
        var message = FirstMessage(response);

        if (response.IsSuccess && response.Confirmation is not null)
        {
            var confirmation = BancardMapper.ToConfirmation(response.Confirmation, shopProcessId);
            var state = confirmation.IsApproved ? BancardPaymentState.Approved : BancardPaymentState.Rejected;
            return new BancardConfirmationResult(state, confirmation, message);
        }

        BancardPaymentState? known = message?.Key switch
        {
            "PaymentNotFoundError" => BancardPaymentState.NotPaidYet,
            "AlreadyRollbackedError" => BancardPaymentState.RolledBack,
            "BuyNotFoundError" => BancardPaymentState.NotFound,
            _ => null
        };

        return known is { } knownState
            ? new BancardConfirmationResult(knownState, Confirmation: null, message)
            : throw Failure(path, status, message);
    }

    public async Task<BancardRollbackResult> RollbackAsync(long shopProcessId, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.ValidateShopProcessId(shopProcessId);
        const string path = "single_buy/rollback";
        var operation = new ShopProcessOperation
        {
            Token = BancardTokens.Rollback(_options.PrivateKey, shopProcessId),
            ShopProcessId = shopProcessId
        };

        var (status, response) = await SendAsync<ResponseDto>(HttpMethod.Post, path, operation, extra: null, cancellationToken);
        var message = FirstMessage(response);
        if (response.IsSuccess)
        {
            return new BancardRollbackResult(BancardRollbackOutcome.RolledBack, message);
        }

        BancardRollbackOutcome? outcome = message?.Key switch
        {
            "PaymentNotFoundError" => BancardRollbackOutcome.NothingToRollBack,
            "AlreadyRollbackedError" => BancardRollbackOutcome.AlreadyRolledBack,
            "TransactionAlreadyConfirmed" => BancardRollbackOutcome.AlreadySettled,
            "BuyNotFoundError" => BancardRollbackOutcome.NotFound,
            _ => null
        };

        return outcome is { } known
            ? new BancardRollbackResult(known, message)
            : throw Failure(path, status, message);
    }

    public BancardConfirmationNotice ParseConfirmationNotice(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return Malformed;
        }

        NoticeDto? notice;
        try
        {
            notice = JsonSerializer.Deserialize<NoticeDto>(rawBody, BancardJson.Options);
        }
        catch (JsonException)
        {
            return Malformed;
        }

        var operation = notice?.Operation;
        if (operation is null
            || !BancardMapper.TryParseLong(operation.ShopProcessId, out var shopProcessId)
            || !BancardMapper.TryParseDecimal(operation.Amount, out var amount)
            || string.IsNullOrEmpty(operation.Currency)
            || string.IsNullOrEmpty(operation.Token))
        {
            return Malformed;
        }

        return BancardTokens.MatchesConfirm(_options.PrivateKey, shopProcessId, operation.Amount, amount, operation.Currency, operation.Token)
            ? new BancardConfirmationNotice(BancardNoticeStatus.Valid, BancardMapper.ToConfirmation(operation, shopProcessId))
            : new BancardConfirmationNotice(BancardNoticeStatus.InvalidSignature, Confirmation: null);
    }

    public Task<BancardProcess> CardsNewAsync(BancardCardsNewRequest request, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.Validate(request);
        var operation = new CardsNewOperation
        {
            Token = BancardTokens.CardsNew(_options.PrivateKey, request.CardId, request.UserId),
            CardId = request.CardId,
            UserId = request.UserId,
            UserCellPhone = request.UserCellPhone,
            UserMail = request.UserMail,
            ReturnUrl = request.ReturnUrl.AbsoluteUri
        };

        return OpenProcessAsync("cards/new", operation, cancellationToken);
    }

    public async Task<IReadOnlyList<BancardCard>> GetUserCardsAsync(long userId, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.ValidatePositive(userId, nameof(userId));
        var operation = new TokenOperation { Token = BancardTokens.UserCards(_options.PrivateKey, userId) };

        var response = await SendOrThrowAsync<UserCardsResponseDto>(
            HttpMethod.Post, $"users/{BancardFormat.Id(userId)}/cards", operation, cancellationToken);
        return (response.Cards ?? []).Select(BancardMapper.ToCard).ToList();
    }

    public async Task<BancardConfirmation> ChargeAsync(BancardChargeRequest request, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.Validate(request);
        const string path = "charge";
        var amount = BancardFormat.Amount(request.Amount);
        var currency = request.Currency.Value;
        var operation = new ChargeOperation
        {
            Token = BancardTokens.Charge(_options.PrivateKey, request.ShopProcessId, amount, currency, request.AliasToken),
            ShopProcessId = request.ShopProcessId,
            Amount = amount,
            Currency = currency,
            NumberOfPayments = request.NumberOfPayments,
            AliasToken = request.AliasToken,
            Description = request.Description,
            AdditionalData = request.AdditionalData
        };

        var (status, response) = await SendAsync<ChargeResponseDto>(HttpMethod.Post, path, operation, extra: null, cancellationToken);
        var result = response.Operation ?? response.Confirmation;
        if (result is null)
        {
            throw Failure(path, status, FirstMessage(response));
        }

        if (string.IsNullOrEmpty(result.Response) && !string.IsNullOrEmpty(result.ProcessId))
        {
            throw new NotSupportedException(
                "Bancard pidio 3DS para este cobro (devolvio un process_id para el iframe Charge3DS) y este paquete " +
                "todavia no lo soporta. Ver TODO.md del repo.");
        }

        return BancardMapper.ToConfirmation(result, request.ShopProcessId);
    }

    public async Task DeleteCardAsync(long userId, string aliasToken, CancellationToken cancellationToken = default)
    {
        BancardRequestValidation.ValidatePositive(userId, nameof(userId));
        ArgumentException.ThrowIfNullOrWhiteSpace(aliasToken);
        var operation = new DeleteCardOperation
        {
            Token = BancardTokens.DeleteCard(_options.PrivateKey, userId, aliasToken),
            AliasToken = aliasToken
        };

        await SendOrThrowAsync<ResponseDto>(HttpMethod.Delete, $"users/{BancardFormat.Id(userId)}/cards", operation, cancellationToken);
    }

    /// <summary>Abre un proceso de iframe (<c>single_buy</c>, <c>cards/new</c>): la respuesta solo trae el <c>process_id</c>.</summary>
    private async Task<BancardProcess> OpenProcessAsync(string path, object operation, CancellationToken cancellationToken)
    {
        var (status, response) = await SendAsync<ProcessResponseDto>(HttpMethod.Post, path, operation, extra: null, cancellationToken);
        return response.IsSuccess && !string.IsNullOrEmpty(response.ProcessId)
            ? new BancardProcess(response.ProcessId)
            : throw Failure(path, status, FirstMessage(response));
    }

    /// <summary>Para los endpoints sin estados de negocio: todo lo que no es <c>success</c> es un error.</summary>
    private async Task<T> SendOrThrowAsync<T>(HttpMethod method, string path, object operation, CancellationToken cancellationToken)
        where T : ResponseDto
    {
        var (status, response) = await SendAsync<T>(method, path, operation, extra: null, cancellationToken);
        return response.IsSuccess ? response : throw Failure(Label(method, path), status, FirstMessage(response));
    }

    private async Task<(HttpStatusCode Status, T Body)> SendAsync<T>(
        HttpMethod method,
        string path,
        object operation,
        string[]? extra,
        CancellationToken cancellationToken) where T : class
    {
        var envelope = new RequestEnvelope { PublicKey = _options.PublicKey, Operation = operation, ExtraResponseAttributes = extra };
        using var request = new HttpRequestMessage(method, ApiPath + path)
        {
            Content = new StringContent(JsonSerializer.Serialize(envelope, BancardJson.Options), Encoding.UTF8, "application/json")
        };

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return (response.StatusCode, BancardJson.ReadResponse<T>(Label(method, path), response.StatusCode, body));
    }

    private static string Label(HttpMethod method, string path) => method == HttpMethod.Post ? path : $"{method} {path}";

    private static BancardMessage? FirstMessage(ResponseDto response) =>
        response.Messages is [var first, ..] ? BancardMapper.ToMessage(first) : null;

    private static BancardApiException Failure(string operation, HttpStatusCode status, BancardMessage? message)
    {
        var detail = message is null ? "sin mensaje" : $"{message.Key}: {message.Description}";
        return new BancardApiException($"Bancard rechazo {operation} (HTTP {(int)status}, {detail}).", status, message);
    }
}
