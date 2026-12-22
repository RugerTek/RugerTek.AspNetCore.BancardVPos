# RugerTek.AspNetCore.BancardVPOS

Cliente .NET para el **vPOS 2.0 de Bancard** (Paraguay): pago ocasional con el iframe de Bancard,
consulta del estado, rollback y validacion del aviso de confirmacion.

- .NET 10. Una aplicacion en .NET 8 o 9 puede seguir con la version 1.1.3.
- Trae un skill para agentes de IA en `skills/bancard-vpos` (ver abajo).
- Implementa la API de Bancard; la pagina que muestra el iframe es del comercio.

## Instalar

```bash
dotnet add package RugerTek.AspNetCore.BancardVPOS
```

## Configurar

```csharp
builder.Services.AddBancardServices(o => builder.Configuration.GetSection("Bancard").Bind(o));
```

```json
"Bancard": { "Environment": "Staging", "PublicKey": "...", "PrivateKey": "..." }
```

Las claves salen del portal de comercios de Bancard (un juego por ambiente). `Environment` es obligatorio
(`Staging` o `Production`): sin el, o sin claves, la aplicacion no arranca y el error dice que falta.

`AddBancardServices` devuelve el `IHttpClientBuilder`, para agregar handlers (por ejemplo, un log de cada
pedido y respuesta) o politicas de resiliencia.

## Cobrar

```csharp
// 1. Abrir el proceso (no cobra nada)
var process = await bancard.SingleBuyAsync(new BancardSingleBuyRequest
{
    ShopProcessId = intento.Id,          // unico por intento, de una secuencia
    Amount = 150000m,
    Description = "Fotos evento 85",     // hasta BancardSingleBuyRequest.MaxDescriptionLength (20)
    ReturnUrl = new Uri($"https://mitienda.com.py/pago/resultado?id={intento.Id}"),
    CancelUrl = new Uri($"https://mitienda.com.py/pago/resultado?id={intento.Id}")
});
```

```html
<!-- 2. Mostrar el iframe en tu pagina -->
<div id="iframe-container"></div>
<script src="(bancard.CheckoutScriptUrl)"></script>
<script>Bancard.Checkout.createForm('iframe-container', 'PROCESS_ID', { styles: { "button-background-color": "#2a3a4d" } });</script>
```

El formulario necesita al menos 320 px de ancho y los colores van dentro de `styles` (detalles en
[skills/bancard-vpos/SKILL.md](skills/bancard-vpos/SKILL.md)).

```csharp
// 3. Recibir el aviso en la URL de confirmacion cargada en el portal de Bancard
app.MapPost("/webhooks/bancard", async (HttpRequest http, IBancardVPos bancard) =>
{
    using var reader = new StreamReader(http.Body);
    var notice = bancard.ParseConfirmationNotice(await reader.ReadToEndAsync());
    if (notice is not { Status: BancardNoticeStatus.Valid, Confirmation: { } confirmation })
        return Results.BadRequest();

    // confirmar el intento confirmation.ShopProcessId si confirmation.IsApproved (idempotente, comparando monto).
    // NO llamar a GetConfirmationAsync aca: Bancard no la contesta hasta recibir este 200 (se cuelga 30 s).
    return Results.Content(BancardConfirmationNotice.AcknowledgeJson, "application/json");
});

// 4. Ante la duda (o si el aviso no llego: Bancard no lo reintenta), consultar
var result = await bancard.GetConfirmationAsync(intento.Id);   // Approved, Rejected, NotPaidYet, RolledBack, NotFound

// Anular en el dia
var rollback = await bancard.RollbackAsync(intento.Id);       // RolledBack, AlreadySettled (pedir en el portal), ...
```

El ejemplo completo y ejecutable esta en [`samples/BancardSample`](samples/BancardSample/Program.cs).

## Para agentes de IA

El paquete incluye `skills/bancard-vpos/SKILL.md`: el flujo completo, los estados, los errores, las reglas
de Bancard que afectan la UI y lo que el paquete **no** cubre. Para usarlo en un proyecto, copia la carpeta
desde el paquete (`~/.nuget/packages/rugertek.aspnetcore.bancardvpos/<version>/skills/`) a la carpeta de skills
de tu agente, y agrega una linea en el `AGENTS.md` o `CLAUDE.md` del proyecto:

```markdown
- Pagos con Bancard: leer skills/bancard-vpos/SKILL.md antes de tocar el cobro.
```

## Pasar de 1.x a 2.0

| 1.x | 2.0 |
|---|---|
| `AddBancardServices(o => ..., staging: true)` | `AddBancardServices(o => ...)` con `o.Environment = BancardEnvironment.Staging` |
| `BancardVPosConfiguration` | `BancardVPosOptions` |
| `int ShopProcessId`, `double Amount` | `long ShopProcessId`, `decimal Amount` |
| `SingleBuyAsync` devuelve `BancardResponse` con `Status` | devuelve `BancardProcess`; un rechazo tira `BancardApiException` |
| `GetSingleBuyConfirmation` | `GetConfirmationAsync`, con `State` ya interpretado |
| `SingleBuyRollback` | `RollbackAsync`, con `Outcome` ya interpretado |
| `ValidateSingleBuyConfirmToken` | `ParseConfirmationNotice(rawBody)` |
| `CardsNew`, `UsersCard`, `Charge`, `Delete` | `CardsNewAsync`, `GetUserCardsAsync`, `ChargeAsync`, `DeleteCardAsync` |
| `ZimpleSingleBuyAsync(BancardZimpleSingleBuyRequest)` | `ZimpleSingleBuyAsync(request, phoneNumber)` |

Cambios de comportamiento: el monto se manda siempre con punto (la 1.x usaba la cultura del servidor),
`CancelUrl` es obligatoria (Bancard la exige), y las respuestas que no son JSON tiran
`BancardUnexpectedResponseException` en vez de fallar al deserializar.

## Links

- Portal de comercios (claves, URL de confirmacion, certificacion, manual): https://comercios.bancard.com.py
- Script del iframe: https://github.com/Bancard/bancard-checkout-js

## Licencia

MIT. RugerTek S.A. no se hace cargo del uso; use a su propio riesgo.
