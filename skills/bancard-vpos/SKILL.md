---
name: bancard-vpos
description: Integrar pagos con Bancard vPOS 2.0 (Paraguay) usando el paquete RugerTek.AspNetCore.BancardVPOS. Usar al implementar o revisar un cobro con el iframe de Bancard (single_buy), el endpoint que recibe la confirmacion de Bancard, la consulta del estado de un pago, el rollback/anulacion, pagos abandonados, o al preparar la certificacion del comercio con Bancard.
---

# Bancard vPOS 2.0 con RugerTek.AspNetCore.BancardVPOS

El cobro **no ocurre en tu servidor**: abris un proceso, el comprador paga en un iframe de Bancard dentro de
tu pagina, y Bancard te avisa por un POST. Todo lo de abajo sale de eso.

## Cubre / no cubre

| Cubre | No cubre (no lo inventes; ver TODO.md del repo) |
|---|---|
| Pago ocasional con iframe (`SingleBuyAsync`, Zimple) | Facturacion electronica de Bancard (`billing`) |
| Consulta del estado (`GetConfirmationAsync`) | Preautorizaciones |
| Rollback / anulacion del dia (`RollbackAsync`) | Cobro con token **con 3DS** (`ChargeAsync` tira `NotSupportedException` si Bancard lo pide) |
| Validar el aviso (`ParseConfirmationNotice`) | `iva_amount`, `ticket_number`, catalogo de codigos de respuesta |
| Catastro y cobro con tarjeta guardada sin 3DS | Pago con QR, debito automatico, cuotas promocionales |

## Registro

```csharp
builder.Services.AddBancardServices(o => builder.Configuration.GetSection("Bancard").Bind(o))
    .AddHttpMessageHandler<MiLogDeBancard>(); // opcional: guardar pedido/respuesta como evidencia
```

```json
"Bancard": { "Environment": "Staging", "PublicKey": "...", "PrivateKey": "..." }
```

- `Environment` (`Staging` | `Production`) **no tiene default**: sin el, la app no arranca. Es a proposito.
- Claves: portal de comercios de Bancard, un juego por ambiente. La privada nunca va al frontend.
- Staging es `https://vpos.infonet.com.py:8888`: el servidor necesita salida al puerto 8888.

## Flujo completo

1. **Crear el intento** en tu base: cobro `Pending` con un `shop_process_id` **nuevo** (secuencia de la base,
   `long`, 1 a 15 digitos), monto y moneda. Bancard rechaza un id repetido para siempre
   (`InvalidOperationError`, "Shop process has already been taken"), tambien despues de un rechazo:
   **cada reintento necesita un id nuevo**, asi que el id es del intento, no del pedido.
2. **Abrir el proceso**: `SingleBuyAsync` con `ReturnUrl` y `CancelUrl` (las dos obligatorias; Bancard rechaza
   sin `cancel_url` aunque el manual diga opcional). Meter el id en la URL: `.../pago/resultado?id=123`.
   `Description` hasta `BancardSingleBuyRequest.MaxDescriptionLength` (20) caracteres; si no, `ArgumentException`. Devuelve `ProcessId`: guardalo con el intento.
3. **Mostrar el iframe** en una pagina tuya:
   ```html
   <div id="iframe-container" style="min-width:320px"></div>
   <script src="(bancard.CheckoutScriptUrl)"></script>
   <script>
     Bancard.Checkout.createForm('iframe-container', '(ProcessId)', {
       styles: { "button-background-color": "#2a3a4d", "button-text-color": "#ffffff" }
     });
   </script>
   ```
   - El formulario **se corta con menos de 320 px** de ancho (medido): en el celular dale todo el ancho
     disponible, no lo metas dentro de tarjetas con padding.
   - El script crea el iframe con `width:100%` y le ajusta el alto con `postMessage` (unos 390 px).
   - Colores: con el script 4.0.0 van **dentro de `styles`**. Sueltos, como el ejemplo del manual (que es
     del script 1.0.0), no hacen nada. Las claves validas las lista `GET {ambiente}/checkout/allowed_styles`
     (hexadecimal; una clave desconocida solo avisa en la consola).
   - El formulario trae pestañas **Tarjeta, QR Bancard y PIX** (se prenden en el portal). No lo presentes
     como "solo tarjeta".
   - En Chrome DevTools, la emulacion de pantalla retina (DPR 2 o 3) muestra el iframe cortado. Es de la
     emulacion: con DPR 1 o en un celular real se ve bien.
   Si el sitio tiene CSP: permitir el script y el frame de `vpos.infonet.com.py` (y `:8888` en staging).
4. **Recibir el aviso** en la URL de confirmacion (ver abajo).
5. **Pagina de resultado** (`ReturnUrl`): el iframe agrega `status` y `description` (con `&` si la URL ya
   trae `?`), que **cualquiera puede escribir**. No lo uses para decidir nada: consulta `GetConfirmationAsync(id)` o tu base.
6. **Barrido**: Bancard **no reintenta** el aviso. Un job (nunca el endpoint del aviso) consulta los intentos `Pending` con
   `GetConfirmationAsync`. Si a los ~10 minutos sigue `NotPaidYet`, cerralo con `RollbackAsync`
   (recomendacion de Bancard) y marcalo abandonado. Solo `NothingToRollBack` es un abandono limpio:
   `RolledBack` quiere decir que el comprador pago justo entre la consulta y el rollback y se le anulo el pago
   (el aviso pudo haberlo dado por pagado). Alerta y conciliar a mano.

## Endpoint de confirmacion

```csharp
app.MapPost("/webhooks/bancard", async (HttpRequest http, IBancardVPos bancard, ...) =>
{
    using var reader = new StreamReader(http.Body);
    var raw = await reader.ReadToEndAsync();      // guardar el crudo antes de nada
    if (bancard.ParseConfirmationNotice(raw) is not { Status: BancardNoticeStatus.Valid, Confirmation: { } c })
        return Results.BadRequest();

    // buscar el intento por c.ShopProcessId; si ya es terminal, no hacer nada (obligatorio, ver abajo)
    // comparar c.Amount y c.Currency con lo guardado; si no coinciden, NO confirmar
    // c.IsApproved ? confirmar : marcar rechazado (el comprador puede reintentar con un id nuevo)
    return Results.Content(BancardConfirmationNotice.AcknowledgeJson, "application/json");
});
```

- Contestar **200 con `{"status":"success"}` en menos de 30 s**. Trabajo pesado (correos, etc.), despues.
- **No llames a `GetConfirmationAsync` dentro del endpoint del aviso.** Bancard no contesta esa consulta
  hasta recibir tu 200: las dos partes se esperan, vencen los 30 s y el aviso queda como fallido (probado en
  staging). Usa lo que trae el aviso valido (`c.IsApproved`, monto, tarjeta).
- **La firma del aviso cubre solo id, monto y moneda**, no el resultado: el aviso de un rechazo se puede
  reenviar cambiado a aprobado con una firma valida. Por eso el primer resultado que se guarda es el que
  queda, y el body crudo (trae la firma) no va a logs abiertos.
- Bancard llama a la URL agregandole `?output=json`. No hace falta hacer nada con eso.
- El aviso trae `extra_attributes` y `security_information` dentro de `operation` (el paquete los mapea igual
  que en la consulta).
- La URL se carga **solo en el portal de Bancard**, una para staging y otra para produccion; no se manda por
  API. Tiene que ser publica: en local, un tunel (ngrok o similar).
- Endpoint anonimo: la seguridad es la firma (`ParseConfirmationNotice` la valida en tiempo constante).

## Estados

`GetConfirmationAsync` devuelve `BancardPaymentState`:

| Estado | Que hacer |
|---|---|
| `Approved` | Confirmar (si monto y moneda coinciden). |
| `Rejected` | Intento terminado. Mostrar `ResponseDescription`. Reintento = id nuevo. |
| `NotPaidYet` | Normal mientras esta en el iframe. A los ~10 min: `RollbackAsync` y abandonado. |
| `RolledBack` | Anulado. |
| `NotFound` | Bancard no conoce el id: bug o ambiente equivocado. |

`RollbackAsync` devuelve `BancardRollbackOutcome`. Es seguro repetirlo. `AlreadySettled` significa que ya se
"cupono" (paso el cierre del dia): **no se puede anular por API**, se pide en el portal (Soporte / Anulaciones).

## Errores

- `BancardApiException`: credenciales (`InvalidTokenError` = clave privada mala o de otro ambiente), datos
  (`InvalidOperationError`, el mensaje dice cual) o Bancard caido (`PosCommunicationError`: reintentar).
  Bancard contesta errores con 403/404/422/500 **y un JSON**: no son fallas de red.
- `BancardUnexpectedResponseException`: no vino JSON. Ya paso con el firewall de Bancard (HTML "Request
  Rejected" con HTTP 200).
- `ArgumentException`: el pedido esta mal armado; el mensaje dice que corregir. No se llamo a Bancard.

## Reglas de Bancard que afectan la UI

- Pantalla de resultado: **mostrar** fecha y hora, `ShopProcessId`, monto y `ResponseDescription`.
  **No mostrar** `AuthorizationNumber`, `ResponseCode`, `ExtendedResponseDescription` ni `SecurityInformation`.
- Una tarjeta con 7 rechazos en 24 h (o 35 en 30 dias) queda bloqueada en el comercio. No reintentar en loop.
- Solo guaranies (`PYG`) segun el manual.
- La comision no viene en ninguna respuesta: si la necesitas, calculala con las tasas del contrato y
  `ExtraAttributes.PaymentCardType` (`credit` / `debit` / `account_debit`).

## Probar

- Tests: `BancardTestNotices.Approved(privateKey, id, monto)` arma un aviso firmado para tu endpoint.
- Staging con tarjetas de prueba: las da Bancard en el portal. Un pago aprobado en staging se puede anular
  con `RollbackAsync` el mismo dia.
- Certificacion: el portal tiene una lista de pruebas (incluye anular un pago aprobado). Despues soporte de
  Bancard prueba sobre una URL publica tuya y habilita produccion.

Detalle de cada metodo, campos y mediciones en staging: [references/api.md](references/api.md).
