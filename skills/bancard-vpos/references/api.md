# Referencia de IBancardVPos

Manual de Bancard: "eCommerce Bancard - Compra simple", version 1.25.1. Los comentarios XML del paquete
repiten lo esencial de cada miembro.

## Metodos

| Metodo | Endpoint | Firma md5 |
|---|---|---|
| `SingleBuyAsync` / `ZimpleSingleBuyAsync` | `POST vpos/api/0.3/single_buy` | `private_key + shop_process_id + amount + currency` |
| `GetConfirmationAsync` | `POST vpos/api/0.3/single_buy/confirmations` | `private_key + shop_process_id + "get_confirmation"` |
| `RollbackAsync` | `POST vpos/api/0.3/single_buy/rollback` | `private_key + shop_process_id + "rollback" + "0.00"` |
| `ParseConfirmationNotice` | (aviso que manda Bancard) | `private_key + shop_process_id + "confirm" + amount + currency` |
| `CardsNewAsync` | `POST vpos/api/0.3/cards/new` | `private_key + card_id + user_id + "request_new_card"` |
| `GetUserCardsAsync` | `POST vpos/api/0.3/users/{user_id}/cards` | `private_key + user_id + "request_user_cards"` |
| `ChargeAsync` | `POST vpos/api/0.3/charge` | `private_key + shop_process_id + "charge" + amount + currency + alias_token` |
| `DeleteCardAsync` | `DELETE vpos/api/0.3/users/{user_id}/cards` | `private_key + "delete_card" + user_id + alias_token` |

`amount` siempre con 2 decimales y punto (`10000.00`), sin importar la cultura del servidor; el paquete lo
hace. Una coma produce un HTTP 500 de Bancard.

## Campos del pedido (`BancardSingleBuyRequest`)

| Campo | Regla |
|---|---|
| `ShopProcessId` | `long`, 1 a 15 digitos, unico por intento para siempre. |
| `Amount` | `decimal` > 0, hasta 2 decimales (el paquete rechaza 3 para no cobrar otro monto). |
| `Currency` | `BancardCurrency.Guarani` por defecto. |
| `Description` | Opcional, hasta 20 caracteres (staging acepta mas; el manual dice 20). |
| `ReturnUrl`, `CancelUrl` | Obligatorias, absolutas http/https, hasta 255 caracteres. |
| `AdditionalData` | Solo con convenios de promociones; hasta 255. Con Zimple va vacio. |

El paquete pide siempre `extra_response_attributes` (tipo, marca y numero enmascarado de tarjeta, y origen)
en `single_buy` y `confirmation.extra_attributes` en la consulta; llegan en `BancardConfirmation.ExtraAttributes`.

## Medido en staging (2026-12-17/18)

| Caso | Respuesta |
|---|---|
| `single_buy` sin `cancel_url` | error "Cancel url can't be blank" |
| `single_buy` con `shop_process_id` repetido | 403 `InvalidOperationError` "Shop process has already been taken" |
| `single_buy` con clave privada equivocada | 403 `InvalidTokenError` |
| `single_buy` con monto con coma (`10000,00`) | 500 "invalid value for BigDecimal()" |
| Consulta de un proceso sin pagar | 404 `PaymentNotFoundError` |
| Consulta de un id que nunca existio | 404 `BuyNotFoundError` |
| Rollback de un proceso sin pagar | 404 `PaymentNotFoundError` (el proceso queda cerrado) |
| Consulta despues de ese rollback | 422 `AlreadyRollbackedError` |
| Pedido con User-Agent de Python urllib | 200 con HTML "Request Rejected" (firewall) |
| Content-Type `text/plain` | aceptado (el paquete manda `application/json`) |

## Ejemplo de aviso de confirmacion (manual)

```json
{
  "operation": {
    "token": "...",
    "shop_process_id": "12313",
    "response": "S",
    "response_details": "Procesado Satisfactoriamente",
    "amount": "10100.00",
    "currency": "PYG",
    "authorization_number": "123456",
    "ticket_number": "123456789123456",
    "response_code": "00",
    "response_description": "Transaccion aprobada.",
    "extended_response_description": null,
    "security_information": {
      "customer_ip": "123.123.123.123",
      "card_source": "I",
      "card_country": "Croacia",
      "version": "0.3",
      "risk_index": "0"
    }
  }
}
```

Aprobado = `response` `S` **y** `response_code` `00` (`BancardConfirmation.IsApproved`).

## Ambientes

| | API | Script del iframe |
|---|---|---|
| Staging | `https://vpos.infonet.com.py:8888` | `https://vpos.infonet.com.py:8888/checkout/javascript/dist/bancard-checkout-4.0.0.js` |
| Produccion | `https://vpos.infonet.com.py` | `https://vpos.infonet.com.py/checkout/javascript/dist/bancard-checkout-4.0.0.js` |

`IBancardVPos.CheckoutScriptUrl` devuelve el del ambiente configurado.
