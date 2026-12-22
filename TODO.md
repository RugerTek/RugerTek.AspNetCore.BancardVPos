# Pendientes

Lo que el paquete no cubre a proposito (version 2.0). Cada punto dice donde esta en el manual de Bancard
("eCommerce Bancard - Compra simple", 1.25.1). Antes de tomar uno, leer esa seccion del manual vigente.

## Funcionalidad

- **Cobro con token con 3DS** (`charge` + `confirmation.process_id` + iframe `Bancard.Charge3DS`). El manual
  1.25.1 pide mandar siempre `extra_response_attributes: ["confirmation.process_id"]`. Hoy `ChargeAsync` no
  lo manda y tira `NotSupportedException` si Bancard devuelve un `process_id`. Falta tambien `return_url`.
- **Preautorizaciones** (`preauthorization`, `preauthorizations/confirm`, rollback de preautorizacion).
- **Facturacion electronica de Bancard** (elemento `billing` en `single_buy` y `charge`). Ojo: un comercio
  que ya factura por otro lado no debe mandarlo.
- **`iva_amount`** en `single_buy`/`charge`, y `iva_ticket_number` en la respuesta.
- **`ticket_number`** en `BancardConfirmation` (viene en el aviso y en la consulta; hoy se ignora).
- **`cards.bancard_proccesed`** en `extra_response_attributes` de `GetUserCardsAsync`.
- **Pago con QR**, debito automatico, `cards/new` con `test_client`.
- **Catalogo de codigos de respuesta** (`response_code`): hoy solo se interpreta `00`.
- **Limite de 5 tarjetas por usuario** en `CardsNewAsync`: hoy lo rechaza Bancard, sin mensaje propio.

## A verificar en staging

- Donde va `extra_response_attributes` en la consulta: el manual lo pone al lado de `operation` en la tabla y
  dentro en el ejemplo. Hoy se manda en los dos lugares y funciona. Cuando se confirme cual alcanza, dejar uno.

## Publicacion

- La politica de Trusted Publishing en nuget.org la crea el dueno del paquete (ver `.github/workflows/release.yml`).
