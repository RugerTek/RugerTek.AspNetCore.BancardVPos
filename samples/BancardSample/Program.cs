// Ejemplo minimo del flujo de pago ocasional con iframe. Las claves NO van en appsettings.json (repo publico):
//   dotnet user-secrets set Bancard:PublicKey  "..."
//   dotnet user-secrets set Bancard:PrivateKey '...'
// y despues: dotnet run, abrir http://localhost:5080

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Encodings.Web;
using RugerTek.AspNetCore.BancardVPOS;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBancardServices(options => builder.Configuration.GetSection("Bancard").Bind(options));

var app = builder.Build();

// En una aplicacion real esto es la base: el cobro con su shop_process_id (de una secuencia), monto y estado.
var payments = new ConcurrentDictionary<long, decimal>();
var nextShopProcessId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
var guarani = new CultureInfo("es-PY");

app.MapGet("/", () => Page("Pagar con Bancard", """
    <form method="post" action="/pagar">
      <label>Monto en guaranies <input name="amount" type="number" min="1" value="10000" required></label>
      <button>Pagar</button>
    </form>
    """));

app.MapPost("/pagar", async (HttpRequest http, IBancardVPos bancard, CancellationToken ct) =>
{
    var form = await http.ReadFormAsync(ct);
    if (!decimal.TryParse(form["amount"], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
    {
        return Results.BadRequest("Monto invalido.");
    }

    var shopProcessId = Interlocked.Increment(ref nextShopProcessId);
    payments[shopProcessId] = amount;

    var resultUrl = new Uri($"{http.Scheme}://{http.Host}/resultado?id={shopProcessId}");
    var process = await bancard.SingleBuyAsync(new BancardSingleBuyRequest
    {
        ShopProcessId = shopProcessId,
        Amount = amount,
        Description = "Compra de prueba",
        ReturnUrl = resultUrl,
        CancelUrl = resultUrl
    }, ct);

    return Results.Redirect($"/pagar/{shopProcessId}?process={Uri.EscapeDataString(process.ProcessId)}");
});

app.MapGet("/pagar/{id:long}", (long id, string process, IBancardVPos bancard) => Page("Pago", $$"""
    <p>Pedido {{id}}: {{Money(payments.GetValueOrDefault(id))}}</p>
    <div id="iframe-container" style="min-width:320px"></div>
    <script src="{{bancard.CheckoutScriptUrl}}"></script>
    <script>
      Bancard.Checkout.createForm('iframe-container', '{{JavaScriptEncoder.Default.Encode(process)}}', {});
    </script>
    """));

// El iframe trae aca al navegador con ?status=... que cualquiera puede escribir: el estado se consulta a Bancard.
app.MapGet("/resultado", async (long id, IBancardVPos bancard, CancellationToken ct) =>
{
    var result = await bancard.GetConfirmationAsync(id, ct);
    var body = result.State switch
    {
        // Bancard exige mostrar fecha y hora, numero de pedido, monto y response_description, y prohibe mostrar
        // el numero de autorizacion, el response_code y la descripcion extendida.
        BancardPaymentState.Approved or BancardPaymentState.Rejected when result.Confirmation is { } c => $"""
            <p><b>{(c.IsApproved ? "Pago aprobado" : "Pago rechazado")}</b></p>
            <p>Fecha y hora: {DateTime.Now:dd/MM/yyyy HH:mm}<br>
               Pedido: {c.ShopProcessId}<br>
               Monto: {Money(c.Amount)}<br>
               {WebUtility.HtmlEncode(c.ResponseDescription)}</p>
            {(c.IsApproved ? $"""<form method="post" action="/anular/{id}"><button>Anular (rollback)</button></form>""" : "")}
            """,
        BancardPaymentState.NotPaidYet => "<p>Todavia no hay pago para este pedido.</p>",
        BancardPaymentState.RolledBack => "<p>Pago anulado.</p>",
        _ => "<p>Bancard no conoce este pedido.</p>"
    };

    return Page("Resultado", body + """<p><a href="/">Volver</a></p>""");
});

app.MapPost("/anular/{id:long}", async (long id, IBancardVPos bancard, CancellationToken ct) =>
{
    var result = await bancard.RollbackAsync(id, ct);
    var text = result.Outcome switch
    {
        BancardRollbackOutcome.RolledBack => "Anulado.",
        BancardRollbackOutcome.AlreadyRolledBack => "Ya estaba anulado.",
        BancardRollbackOutcome.NothingToRollBack => "No habia pago; el pedido quedo cerrado.",
        BancardRollbackOutcome.AlreadySettled => "Ya se cupono: hay que pedir la anulacion en el portal de Bancard.",
        _ => "Bancard no conoce este pedido."
    };

    return Page("Anulacion", $"""<p>{text}</p><p><a href="/resultado?id={id}">Ver estado</a></p>""");
});

// URL de confirmacion: se carga en el portal de Bancard y tiene que ser publica (en local, con un tunel).
app.MapPost("/bancard/confirmacion", async (HttpRequest http, IBancardVPos bancard, ILogger<Program> log) =>
{
    using var reader = new StreamReader(http.Body);
    var raw = await reader.ReadToEndAsync();
    var notice = bancard.ParseConfirmationNotice(raw);

    // En una aplicacion real: guardar el body crudo en un lugar privado (trae la firma), confirmar el cobro una
    // sola vez comparando monto y moneda, y contestar rapido. Bancard no reintenta: lo que no llegue lo levanta un
    // barrido con GetConfirmationAsync.
    log.LogInformation(
        "Aviso de Bancard {Status} para {ShopProcessId}: aprobado {Approved}",
        notice.Status, notice.Confirmation?.ShopProcessId, notice.Confirmation?.IsApproved);

    return notice.Status == BancardNoticeStatus.Valid
        ? Results.Content(BancardConfirmationNotice.AcknowledgeJson, "application/json")
        : Results.BadRequest();
});

app.Run();

string Money(decimal amount) => amount.ToString("N0", guarani) + " Gs";

static IResult Page(string title, string body) => Results.Content($"""
    <!DOCTYPE html>
    <html lang="es">
    <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title></head>
    <body style="font-family:system-ui;max-width:480px;margin:2rem auto">
    <h1>{title}</h1>
    {body}
    </body>
    </html>
    """, "text/html; charset=utf-8");
