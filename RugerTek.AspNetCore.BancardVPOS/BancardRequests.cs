namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>Moneda del cobro.</summary>
public sealed record BancardCurrency
{
    private BancardCurrency(string value) => Value = value;

    /// <summary>Codigo ISO que viaja a Bancard.</summary>
    public string Value { get; }

    /// <summary>Guaranies (<c>PYG</c>). Es la unica moneda que documenta el manual 1.25.1.</summary>
    public static BancardCurrency Guarani { get; } = new("PYG");

    /// <summary>Dolares (<c>USD</c>). Solo si Bancard lo habilito para el comercio.</summary>
    public static BancardCurrency UsDollar { get; } = new("USD");

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>Pedido de un pago ocasional (<see cref="IBancardVPos.SingleBuyAsync"/>).</summary>
public sealed record BancardSingleBuyRequest
{
    /// <summary>Largo maximo de <see cref="Description"/> segun el manual. Uno mas largo tira <see cref="ArgumentException"/>.</summary>
    public const int MaxDescriptionLength = 20;

    /// <summary>
    /// Numero del intento de cobro, generado por el comercio. Mayor a 0 y <b>unico por intento</b>: un
    /// reintento (otra tarjeta, otro dia) necesita uno nuevo. Conviene sacarlo de una secuencia de la base y
    /// guardarlo junto al cobro, porque es lo que trae el aviso y lo que se usa para consultar.
    /// </summary>
    public required long ShopProcessId { get; init; }

    /// <summary>Monto mayor a 0, con hasta 2 decimales. Se manda siempre con punto (<c>10000.00</c>).</summary>
    public required decimal Amount { get; init; }

    /// <summary>Moneda. Por defecto guaranies.</summary>
    public BancardCurrency Currency { get; init; } = BancardCurrency.Guarani;

    /// <summary>
    /// Texto que ve el comprador en el formulario. El manual dice hasta <see cref="MaxDescriptionLength"/>
    /// caracteres; staging acepta mas, pero lo seguro es respetarlos.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Adonde el iframe manda al navegador al terminar, tambien si la tarjeta fue rechazada. Se le agregan
    /// <c>status</c> y <c>description</c> como parametros: son solo informativos, el estado real se consulta
    /// con <see cref="IBancardVPos.GetConfirmationAsync"/>. Incluir el <see cref="ShopProcessId"/> en la URL
    /// para saber que consultar. Absoluta, http o https, hasta 255 caracteres.
    /// </summary>
    public required Uri ReturnUrl { get; init; }

    /// <summary>
    /// Adonde va el navegador si el comprador cancela. El manual lo marca opcional pero Bancard lo exige
    /// ("Cancel url can't be blank"). Puede ser la misma que <see cref="ReturnUrl"/>.
    /// </summary>
    public required Uri CancelUrl { get; init; }

    /// <summary>
    /// Campo reservado de Bancard para promociones con emisores (formato en el manual). Hasta 255
    /// caracteres. Dejarlo vacio si no hay un convenio.
    /// </summary>
    public string? AdditionalData { get; init; }
}

/// <summary>Pedido de catastro de una tarjeta (<see cref="IBancardVPos.CardsNewAsync"/>).</summary>
public sealed record BancardCardsNewRequest
{
    /// <summary>Numero de la tarjeta dentro del usuario, elegido por el comercio. Mayor a 0.</summary>
    public required long CardId { get; init; }

    /// <summary>Id del usuario en el comercio. Mayor a 0. El mismo se usa para listar y borrar sus tarjetas.</summary>
    public required long UserId { get; init; }

    /// <summary>Celular del usuario. Obligatorio.</summary>
    public required string UserCellPhone { get; init; }

    /// <summary>Correo del usuario. Obligatorio.</summary>
    public required string UserMail { get; init; }

    /// <summary>Adonde vuelve el navegador al terminar el catastro. Absoluta, http o https.</summary>
    public required Uri ReturnUrl { get; init; }
}

/// <summary>Cobro con una tarjeta guardada (<see cref="IBancardVPos.ChargeAsync"/>).</summary>
public sealed record BancardChargeRequest
{
    /// <summary>Numero del intento de cobro, unico por intento (igual que en un pago ocasional).</summary>
    public required long ShopProcessId { get; init; }

    /// <summary>Monto mayor a 0, con hasta 2 decimales.</summary>
    public required decimal Amount { get; init; }

    /// <summary>Moneda. Por defecto guaranies.</summary>
    public BancardCurrency Currency { get; init; } = BancardCurrency.Guarani;

    /// <summary>El <see cref="BancardCard.AliasToken"/> recien pedido con <see cref="IBancardVPos.GetUserCardsAsync"/>.</summary>
    public required string AliasToken { get; init; }

    /// <summary>Cuotas. Siempre 1 con debito; con credito las financia el emisor y al comercio le llega el total.</summary>
    public int NumberOfPayments { get; init; } = 1;

    /// <summary>Texto descriptivo del cobro.</summary>
    public string? Description { get; init; }

    /// <summary>Campo reservado de Bancard para promociones. Hasta 255 caracteres.</summary>
    public string? AdditionalData { get; init; }
}
