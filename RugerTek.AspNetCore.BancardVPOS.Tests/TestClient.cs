using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace RugerTek.AspNetCore.BancardVPOS.Tests;

/// <summary>El cliente armado por DI, como en una aplicacion, con un handler que contesta lo que el test diga.</summary>
internal sealed record TestClient(IBancardVPos Client, StubHandler Handler)
{
    public const string PublicKey = "clave-publica";
    public const string PrivateKey = "clave-privada";

    private static readonly Uri Url = new("https://tienda.example/pago/resultado?id=12313");

    /// <summary>Un pedido valido; cada test cambia con <c>with</c> lo que prueba.</summary>
    public static readonly BancardSingleBuyRequest ValidRequest = new()
    {
        ShopProcessId = 12313,
        Amount = 10100m,
        Description = "Fotos",
        ReturnUrl = Url,
        CancelUrl = Url
    };

    public static TestClient Responding(HttpStatusCode status, string body, string mediaType = "application/json")
    {
        var handler = new StubHandler(status, body, mediaType);
        var client = Build(
            options =>
            {
                options.PublicKey = PublicKey;
                options.PrivateKey = PrivateKey;
                options.Environment = BancardEnvironment.Staging;
            },
            handler);
        return new TestClient(client, handler);
    }

    /// <summary>Sin <paramref name="handler"/>, habla con el Bancard de verdad.</summary>
    public static IBancardVPos Build(Action<BancardVPosOptions> configure, HttpMessageHandler? handler = null)
    {
        var services = new ServiceCollection();
        var http = services.AddBancardServices(configure);
        if (handler is not null)
        {
            http.ConfigurePrimaryHttpMessageHandler(() => handler);
        }

        return services.BuildServiceProvider().GetRequiredService<IBancardVPos>();
    }
}

internal sealed class StubHandler(HttpStatusCode status, string body, string mediaType) : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    public string? LastBody { get; private set; }

    /// <summary>El <c>operation</c> del ultimo pedido.</summary>
    public JsonElement LastOperation()
    {
        using var json = JsonDocument.Parse(LastBody ?? "");
        return json.RootElement.GetProperty("operation").Clone();
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
    }
}

/// <summary>Cambia la cultura del hilo mientras dura el <c>using</c>.</summary>
internal sealed class TestCulture : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    private TestCulture(string name) => CultureInfo.CurrentCulture = new CultureInfo(name);

    public static TestCulture Use(string name) => new(name);

    public void Dispose() => CultureInfo.CurrentCulture = _previous;
}
