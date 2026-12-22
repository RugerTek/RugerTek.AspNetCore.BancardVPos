namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>
/// Cliente del vPOS 2.0 de Bancard. Se registra con
/// <see cref="BancardServiceCollectionExtensions.AddBancardServices"/>.
/// <para>
/// Flujo de un pago ocasional: <see cref="SingleBuyAsync"/> devuelve un <c>process_id</c> con el que el
/// frontend monta el iframe de Bancard (script en <see cref="CheckoutScriptUrl"/>). El comprador paga ahi;
/// Bancard avisa al backend con un POST a la URL de confirmacion cargada en su portal
/// (<see cref="ParseConfirmationNotice"/>) y redirige el navegador a <c>return_url</c>.
/// El aviso viene firmado (ver <see cref="ParseConfirmationNotice"/>). Si no llego, la fuente de verdad es <see cref="GetConfirmationAsync"/>.
/// </para>
/// <para>
/// Errores: un rechazo de Bancard que no es un estado de negocio tira <see cref="BancardApiException"/>
/// (con la clave de Bancard en <see cref="BancardApiException.Key"/>); una respuesta que no es JSON (p. ej.
/// el firewall de Bancard) tira <see cref="BancardUnexpectedResponseException"/>; un pedido mal armado tira
/// <see cref="ArgumentException"/> antes de llamar a Bancard. Los errores de red se propagan como
/// <see cref="HttpRequestException"/> o <see cref="TaskCanceledException"/>.
/// </para>
/// </summary>
public interface IBancardVPos
{
    /// <summary>
    /// URL del script <c>bancard-checkout</c> del ambiente configurado. El frontend lo carga y llama a
    /// <c>Bancard.Checkout.createForm('id-del-div', processId, estilos)</c>. El contenedor necesita al menos
    /// 320 px de ancho.
    /// </summary>
    Uri CheckoutScriptUrl { get; }

    /// <summary>
    /// Abre un pago ocasional (<c>single_buy</c>). No cobra nada: devuelve el <c>process_id</c> para montar
    /// el iframe. Pide ademas el tipo de tarjeta, que despues aparece en
    /// <see cref="BancardConfirmation.ExtraAttributes"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="BancardSingleBuyRequest.ShopProcessId"/> tiene que ser nuevo en cada intento: Bancard
    /// rechaza uno repetido con <c>InvalidOperationError</c> ("Shop process has already been taken"), tambien
    /// si el intento anterior fue rechazado o anulado.
    /// </remarks>
    /// <exception cref="ArgumentException">El pedido esta mal armado (el mensaje dice que corregir).</exception>
    /// <exception cref="BancardApiException">Bancard rechazo el pedido.</exception>
    Task<BancardProcess> SingleBuyAsync(BancardSingleBuyRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Igual que <see cref="SingleBuyAsync"/> pero para pagar con la billetera Zimple: Bancard manda un
    /// codigo al celular y el iframe se monta con <c>Bancard.Zimple.createForm</c>.
    /// </summary>
    /// <param name="request">El pedido. <see cref="BancardSingleBuyRequest.AdditionalData"/> tiene que ir vacio: Zimple lo usa para el telefono.</param>
    /// <param name="phoneNumber">Celular con Zimple, p. ej. <c>0981123456</c>.</param>
    /// <param name="cancellationToken">Cancelacion.</param>
    Task<BancardProcess> ZimpleSingleBuyAsync(
        BancardSingleBuyRequest request,
        string phoneNumber,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pregunta a Bancard en que quedo un pago (<c>single_buy/confirmations</c>). Es la fuente de verdad: el
    /// aviso puede no llegar (Bancard no lo reintenta) y el <c>status</c> que el iframe agrega a
    /// <c>return_url</c> lo puede falsear cualquiera.
    /// </summary>
    /// <returns>
    /// Un estado de <see cref="BancardPaymentState"/>. <see cref="BancardPaymentState.NotPaidYet"/> es normal
    /// mientras el comprador esta en el iframe o si lo abandono.
    /// </returns>
    /// <exception cref="BancardApiException">Error de credenciales, de firma o de comunicacion de Bancard.</exception>
    Task<BancardConfirmationResult> GetConfirmationAsync(long shopProcessId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Anula un pago (<c>single_buy/rollback</c>). Sirve el mismo dia del pago (antes de que se "cupone");
    /// despues hay que pedir la anulacion en el portal de comercios. Tambien cierra un pago abandonado:
    /// Bancard recomienda consultar a los 10 minutos sin aviso y, si no se pago, anularlo.
    /// </summary>
    /// <remarks>
    /// Al cerrar un abandonado, solo <see cref="BancardRollbackOutcome.NothingToRollBack"/> es un abandono limpio.
    /// <see cref="BancardRollbackOutcome.RolledBack"/> quiere decir que el comprador pago entre la consulta y el
    /// rollback y ese pago se anulo: la plata vuelve a su tarjeta, pero el aviso pudo haberlo dado por pagado.
    /// Hay que conciliarlo.
    /// </remarks>
    /// <returns>Que paso, en <see cref="BancardRollbackOutcome"/>. Repetirlo es seguro.</returns>
    /// <exception cref="BancardApiException">
    /// Error de credenciales o <c>PosCommunicationError</c> (problema de Bancard: reintentar mas tarde).
    /// </exception>
    Task<BancardRollbackResult> RollbackAsync(long shopProcessId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lee y valida el aviso de confirmacion que Bancard manda por POST a la URL cargada en su portal. Recibe
    /// el body crudo, tal como llego. No llama a Bancard.
    /// </summary>
    /// <remarks>
    /// Bancard espera un 200 con <see cref="BancardConfirmationNotice.AcknowledgeJson"/> en menos de 30 s y
    /// <b>no reintenta</b> si no lo recibe: guardar el body antes de procesarlo y tener un barrido que
    /// consulte <see cref="GetConfirmationAsync"/> los pagos que siguen pendientes.
    /// <para>
    /// <b>No llamar a <see cref="GetConfirmationAsync"/> mientras se contesta el aviso:</b> Bancard no responde
    /// la consulta hasta recibir el 200, asi que se cuelga hasta que vencen los 30 s (probado en staging). Usar
    /// <see cref="BancardConfirmationNotice.Confirmation"/>.
    /// </para>
    /// <para>
    /// La firma cubre solo el <c>shop_process_id</c>, el monto y la moneda: el resultado (<c>response</c>,
    /// <c>response_code</c>) y los datos de la tarjeta no van firmados. Quien tenga el aviso de un rechazo puede
    /// reenviarlo cambiado a aprobado con una firma valida. Por eso se aplica una sola vez: si el intento ya
    /// tiene un resultado, el aviso se ignora. Y el body crudo, que trae la firma, no va a un log que lea cualquiera.
    /// </para>
    /// </remarks>
    BancardConfirmationNotice ParseConfirmationNotice(string rawBody);

    /// <summary>
    /// Abre el catastro (guardado) de una tarjeta (<c>cards/new</c>). Devuelve el <c>process_id</c> para
    /// <c>Bancard.Cards.createForm</c>. Hasta 5 tarjetas por usuario.
    /// </summary>
    Task<BancardProcess> CardsNewAsync(BancardCardsNewRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista las tarjetas guardadas de un usuario. El <see cref="BancardCard.AliasToken"/> sirve para un solo
    /// cobro y vence en minutos: pedir la lista justo antes de <see cref="ChargeAsync"/>.
    /// </summary>
    Task<IReadOnlyList<BancardCard>> GetUserCardsAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cobra con una tarjeta guardada (<c>charge</c>). La respuesta llega en el momento.
    /// </summary>
    /// <remarks>
    /// No soporta el flujo 3DS que exige el manual 1.25.1 (<c>confirmation.process_id</c> + iframe
    /// <c>Charge3DS</c>): si Bancard pide 3DS tira <see cref="NotSupportedException"/>. Ver TODO.md del repo.
    /// Ojo: 7 rechazos de la misma tarjeta en 24 h la bloquean 30 dias en el comercio; no reintentar en loop.
    /// </remarks>
    Task<BancardConfirmation> ChargeAsync(BancardChargeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Borra una tarjeta guardada.</summary>
    Task DeleteCardAsync(long userId, string aliasToken, CancellationToken cancellationToken = default);
}
