namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>Proceso abierto en Bancard. <see cref="ProcessId"/> es lo que recibe el iframe.</summary>
/// <param name="ProcessId">Id del proceso para <c>createForm</c>. No es el <c>shop_process_id</c>.</param>
public sealed record BancardProcess(string ProcessId);

/// <summary>Mensaje tal como lo devuelve Bancard.</summary>
/// <param name="Key">Clave, p. ej. <c>PaymentNotFoundError</c>.</param>
/// <param name="Level"><c>info</c> o <c>error</c>.</param>
/// <param name="Description">Descripcion en texto libre (<c>dsc</c>).</param>
public sealed record BancardMessage(string Key, string? Level, string? Description);

/// <summary>En que quedo un pago segun <see cref="IBancardVPos.GetConfirmationAsync"/>.</summary>
public enum BancardPaymentState
{
    /// <summary>Pagado. <see cref="BancardConfirmationResult.Confirmation"/> tiene el detalle.</summary>
    Approved,

    /// <summary>
    /// Rechazado (fondos, tarjeta, etc.). Ese intento termino: para reintentar hace falta un
    /// <c>shop_process_id</c> nuevo. <see cref="BancardConfirmation.ResponseDescription"/> es lo que se le
    /// muestra al comprador.
    /// </summary>
    Rejected,

    /// <summary>
    /// Todavia no hay pago (<c>PaymentNotFoundError</c>): el comprador sigue en el iframe o lo abandono.
    /// Si pasan ~10 minutos, Bancard recomienda cerrarlo con <see cref="IBancardVPos.RollbackAsync"/>.
    /// </summary>
    NotPaidYet,

    /// <summary>Anulado (<c>AlreadyRollbackedError</c>), pagado o no.</summary>
    RolledBack,

    /// <summary>Bancard no conoce ese <c>shop_process_id</c> (<c>BuyNotFoundError</c>).</summary>
    NotFound
}

/// <summary>Resultado de <see cref="IBancardVPos.GetConfirmationAsync"/>.</summary>
/// <param name="State">El estado, ya interpretado.</param>
/// <param name="Confirmation">Detalle del pago. Solo con <see cref="BancardPaymentState.Approved"/> o <see cref="BancardPaymentState.Rejected"/>.</param>
/// <param name="Message">El mensaje de Bancard en los demas estados.</param>
public sealed record BancardConfirmationResult(
    BancardPaymentState State,
    BancardConfirmation? Confirmation,
    BancardMessage? Message);

/// <summary>Detalle de un pago confirmado o rechazado (consulta, aviso o cobro con tarjeta guardada).</summary>
public sealed record BancardConfirmation
{
    /// <summary>El numero de intento que mando el comercio.</summary>
    public required long ShopProcessId { get; init; }

    /// <summary><c>true</c> solo si <see cref="Response"/> es <c>S</c> y <see cref="ResponseCode"/> es <c>00</c>.</summary>
    public required bool IsApproved { get; init; }

    /// <summary><c>S</c> o <c>N</c>, tal como lo manda Bancard.</summary>
    public required string Response { get; init; }

    /// <summary>
    /// Codigo de la transaccion (<c>00</c> aprobada, <c>05</c> tarjeta inhabilitada, <c>51</c> fondos
    /// insuficientes...). <b>No mostrarlo al comprador</b> (restriccion de Bancard).
    /// </summary>
    public string? ResponseCode { get; init; }

    /// <summary>Descripcion de la respuesta. Es lo que si se le muestra al comprador.</summary>
    public string? ResponseDescription { get; init; }

    /// <summary>Descripcion del proceso.</summary>
    public string? ResponseDetails { get; init; }

    /// <summary>Descripcion extendida. <b>No mostrarla al comprador.</b></summary>
    public string? ExtendedResponseDescription { get; init; }

    /// <summary>Monto que proceso Bancard. Compararlo con el del pedido antes de dar algo por pagado.</summary>
    public required decimal Amount { get; init; }

    /// <summary>Moneda que proceso Bancard (<c>PYG</c>).</summary>
    public required string Currency { get; init; }

    /// <summary>Codigo de autorizacion, solo si fue aprobada. <b>No mostrarlo al comprador.</b></summary>
    public string? AuthorizationNumber { get; init; }

    /// <summary>Datos de riesgo de la tarjeta. <b>No mostrarlos al comprador.</b></summary>
    public BancardSecurityInformation? SecurityInformation { get; init; }

    /// <summary>
    /// Tipo y marca de la tarjeta. Llegan en la consulta porque el cliente los pide siempre; sirven, por
    /// ejemplo, para calcular la comision, que Bancard no informa.
    /// </summary>
    public BancardExtraAttributes? ExtraAttributes { get; init; }
}

/// <summary>Informacion de seguridad de la tarjeta.</summary>
public sealed record BancardSecurityInformation
{
    /// <summary><c>L</c> (local) o <c>I</c> (internacional).</summary>
    public string? CardSource { get; init; }

    /// <summary>IP del comprador.</summary>
    public string? CustomerIp { get; init; }

    /// <summary>Pais de la tarjeta.</summary>
    public string? CardCountry { get; init; }

    /// <summary>Version de la API.</summary>
    public string? Version { get; init; }

    /// <summary>
    /// Indice de riesgo 1-9 (1-3 bajo, 4-6 medio, 7-9 alto). 0 = no se pudo calcular (siempre 0 con debito,
    /// tarjetas internacionales o de otra procesadora).
    /// </summary>
    public int? RiskIndex { get; init; }
}

/// <summary>Datos extra de la tarjeta.</summary>
public sealed record BancardExtraAttributes
{
    /// <summary>
    /// <c>credit</c> (credito o tarjeta no procesada por Bancard), <c>debit</c> (debito procesada por Bancard)
    /// o <c>account_debit</c> (debito en cuenta sin tarjeta: PIX y algunos QR).
    /// </summary>
    public string? PaymentCardType { get; init; }

    /// <summary>Marca, p. ej. <c>VS</c>.</summary>
    public string? PaymentCardBrand { get; init; }

    /// <summary>Numero enmascarado, p. ej. <c>400000******0000</c>.</summary>
    public string? PaymentMaskedCardNumber { get; init; }

    /// <summary>De que flujo vino, p. ej. <c>VPOS-FORM</c>.</summary>
    public string? PaymentOrigin { get; init; }
}

/// <summary>Que paso con un <see cref="IBancardVPos.RollbackAsync"/>.</summary>
public enum BancardRollbackOutcome
{
    /// <summary>Anulado. Si estaba pagado, el dinero vuelve al comprador.</summary>
    RolledBack,

    /// <summary>
    /// No habia pago (<c>PaymentNotFoundError</c>). El manual pide tomarlo como correcto, y el proceso igual
    /// queda cerrado: una consulta posterior devuelve <see cref="BancardPaymentState.RolledBack"/>.
    /// </summary>
    NothingToRollBack,

    /// <summary>Ya estaba anulado (<c>AlreadyRollbackedError</c>). Repetir el rollback es seguro.</summary>
    AlreadyRolledBack,

    /// <summary>
    /// Ya "cuponado" (<c>TransactionAlreadyConfirmed</c>): impacto en el extracto del comprador. No se puede
    /// anular por API; hay que pedirlo en el portal de comercios (Soporte / Anulaciones).
    /// </summary>
    AlreadySettled,

    /// <summary>Bancard no conoce ese <c>shop_process_id</c> (<c>BuyNotFoundError</c>).</summary>
    NotFound
}

/// <summary>Resultado de <see cref="IBancardVPos.RollbackAsync"/>.</summary>
/// <param name="Outcome">Que paso, ya interpretado.</param>
/// <param name="Message">El mensaje de Bancard, si vino.</param>
public sealed record BancardRollbackResult(BancardRollbackOutcome Outcome, BancardMessage? Message);

/// <summary>Validez de un aviso de confirmacion.</summary>
public enum BancardNoticeStatus
{
    /// <summary>Firma correcta: el aviso lo mando Bancard.</summary>
    Valid,

    /// <summary>La firma no coincide: no lo mando Bancard o la clave privada configurada no es la del ambiente.</summary>
    InvalidSignature,

    /// <summary>El body no es un aviso de Bancard (no es JSON o le faltan datos).</summary>
    Malformed
}

/// <summary>Aviso de confirmacion leido con <see cref="IBancardVPos.ParseConfirmationNotice"/>.</summary>
/// <param name="Status">Si el aviso es valido.</param>
/// <param name="Confirmation">El detalle, solo cuando <see cref="Status"/> es <see cref="BancardNoticeStatus.Valid"/>.</param>
public sealed record BancardConfirmationNotice(BancardNoticeStatus Status, BancardConfirmation? Confirmation)
{
    /// <summary>
    /// Body que Bancard espera como respuesta al aviso, con HTTP 200 y <c>application/json</c>, en menos de 30 s.
    /// </summary>
    public const string AcknowledgeJson = "{\"status\":\"success\"}";
}

/// <summary>Tarjeta guardada de un usuario.</summary>
public sealed record BancardCard
{
    /// <summary>Token para un solo cobro con <see cref="IBancardVPos.ChargeAsync"/>. Vence en minutos.</summary>
    public required string AliasToken { get; init; }

    /// <summary>Numero enmascarado.</summary>
    public string? CardMaskedNumber { get; init; }

    /// <summary>Vencimiento (<c>MM/AA</c>).</summary>
    public string? ExpirationDate { get; init; }

    /// <summary>Marca.</summary>
    public string? CardBrand { get; init; }

    /// <summary>El <see cref="BancardCardsNewRequest.CardId"/> con que se guardo.</summary>
    public long CardId { get; init; }

    /// <summary><c>credit</c> o <c>debit</c>.</summary>
    public string? CardType { get; init; }
}
