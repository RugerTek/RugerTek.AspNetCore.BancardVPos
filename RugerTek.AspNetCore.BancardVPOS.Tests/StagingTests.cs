namespace RugerTek.AspNetCore.BancardVPOS.Tests;

/// <summary>
/// Contra el staging real de Bancard. Se saltean si no estan las variables BANCARD_STAGING_PUBLIC_KEY y
/// BANCARD_STAGING_PRIVATE_KEY (claves de staging del portal de comercios). No cobran: no pasan por el iframe.
/// </summary>
public class StagingTests
{
    private static readonly string? PublicKey = Environment.GetEnvironmentVariable("BANCARD_STAGING_PUBLIC_KEY");
    private static readonly string? PrivateKey = Environment.GetEnvironmentVariable("BANCARD_STAGING_PRIVATE_KEY");

    private static IBancardVPos Client(string? privateKey = null)
    {
        Assert.SkipWhen(
            string.IsNullOrEmpty(PublicKey) || string.IsNullOrEmpty(PrivateKey),
            "Sin BANCARD_STAGING_PUBLIC_KEY / BANCARD_STAGING_PRIVATE_KEY.");

        return TestClient.Build(o =>
        {
            o.PublicKey = PublicKey ?? "";
            o.PrivateKey = privateKey ?? PrivateKey ?? "";
            o.Environment = BancardEnvironment.Staging;
        });
    }

    // Unico por corrida: Bancard no acepta un shop_process_id repetido nunca.
    private static long NewShopProcessId() => 900_000_000_000_000 + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 100_000_000_000_000;

    private static BancardSingleBuyRequest Request(long shopProcessId) => new()
    {
        ShopProcessId = shopProcessId,
        Amount = 10000m,
        Description = "Prueba paquete",
        ReturnUrl = new Uri($"http://localhost:5080/resultado?id={shopProcessId}"),
        CancelUrl = new Uri($"http://localhost:5080/resultado?id={shopProcessId}")
    };

    [Fact]
    public async Task Ciclo_de_un_pago_abandonado()
    {
        var client = Client();
        var ct = TestContext.Current.CancellationToken;
        var id = NewShopProcessId();

        var process = await client.SingleBuyAsync(Request(id), ct);
        Assert.False(string.IsNullOrEmpty(process.ProcessId));

        Assert.Equal(BancardPaymentState.NotPaidYet, (await client.GetConfirmationAsync(id, ct)).State);
        Assert.Equal(BancardRollbackOutcome.NothingToRollBack, (await client.RollbackAsync(id, ct)).Outcome);
        Assert.Equal(BancardPaymentState.RolledBack, (await client.GetConfirmationAsync(id, ct)).State);

        var repeated = await Assert.ThrowsAsync<BancardApiException>(() => client.SingleBuyAsync(Request(id), ct));
        Assert.Equal("InvalidOperationError", repeated.Key);
    }

    [Fact]
    public async Task Id_que_nunca_existio()
    {
        var result = await Client().GetConfirmationAsync(12345, TestContext.Current.CancellationToken);
        Assert.Equal(BancardPaymentState.NotFound, result.State);
    }

    [Fact]
    public async Task Clave_privada_equivocada()
    {
        var exception = await Assert.ThrowsAsync<BancardApiException>(
            () => Client(privateKey: "clave-equivocada").SingleBuyAsync(Request(NewShopProcessId()), TestContext.Current.CancellationToken));
        Assert.Equal("InvalidTokenError", exception.Key);
    }
}
