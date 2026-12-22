using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RugerTek.AspNetCore.BancardVPOS.Internal;
using RugerTek.AspNetCore.BancardVPOS.Testing;

namespace RugerTek.AspNetCore.BancardVPOS.Tests;

public class NoticeTests
{
    private static IBancardVPos Client => TestClient.Responding(HttpStatusCode.OK, "{}").Client;

    [Fact]
    public void Aviso_firmado_es_valido()
    {
        var notice = Client.ParseConfirmationNotice(BancardTestNotices.Approved(TestClient.PrivateKey, 12313, 10100m));

        Assert.Equal(BancardNoticeStatus.Valid, notice.Status);
        Assert.True(notice.Confirmation?.IsApproved);
        Assert.Equal(12313, notice.Confirmation?.ShopProcessId);
        Assert.Equal(10100m, notice.Confirmation?.Amount);
    }

    [Fact]
    public void Aviso_rechazado_es_valido_pero_no_aprobado()
    {
        var notice = Client.ParseConfirmationNotice(BancardTestNotices.Rejected(TestClient.PrivateKey, 12313, 10100m));

        Assert.Equal(BancardNoticeStatus.Valid, notice.Status);
        Assert.False(notice.Confirmation?.IsApproved);
        Assert.Equal("51", notice.Confirmation?.ResponseCode);
    }

    [Fact]
    public void Aviso_con_otra_clave_o_monto_cambiado_no_valida()
    {
        Assert.Equal(
            BancardNoticeStatus.InvalidSignature,
            Client.ParseConfirmationNotice(BancardTestNotices.Approved("otra-clave", 12313, 10100m)).Status);

        var tampered = BancardTestNotices.Approved(TestClient.PrivateKey, 12313, 10100m).Replace("10100.00", "100.00");
        Assert.Equal(BancardNoticeStatus.InvalidSignature, Client.ParseConfirmationNotice(tampered).Status);
    }

    [Fact]
    public void Aviso_con_monto_como_numero_valida_igual()
    {
        var token = BancardTokens.Confirm(TestClient.PrivateKey, 12313, "10100.00", "PYG");
        var body = $$$"""{"operation":{"token":"{{{token}}}","shop_process_id":12313,"response":"S","response_code":"00","amount":10100,"currency":"PYG"}}""";

        Assert.Equal(BancardNoticeStatus.Valid, Client.ParseConfirmationNotice(body).Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no es json")]
    [InlineData("<html></html>")]
    [InlineData("""{"operation":{"shop_process_id":"12313"}}""")]
    [InlineData("""{"otra":"cosa"}""")]
    public void Aviso_mal_formado(string body)
    {
        Assert.Equal(BancardNoticeStatus.Malformed, Client.ParseConfirmationNotice(body).Status);
    }
}

public class ValidationTests
{
    private static readonly BancardSingleBuyRequest Valid = TestClient.ValidRequest;

    private static IBancardVPos Client => TestClient.Responding(HttpStatusCode.OK, """{"status":"success","process_id":"x"}""").Client;

    public static TheoryData<BancardSingleBuyRequest, string> Invalid => new()
    {
        { Valid with { ShopProcessId = 0 }, "15 digitos" },
        { Valid with { ShopProcessId = 1_000_000_000_000_000 }, "15 digitos" },
        { Valid with { Amount = 0m }, "mayor a 0" },
        { Valid with { Amount = 10.005m }, "2 decimales" },
        { Valid with { Description = "Descripcion de 25 letras." }, "20 caracteres" },
        { Valid with { ReturnUrl = new Uri("/resultado", UriKind.Relative) }, "absoluta" },
        { Valid with { CancelUrl = new Uri("ftp://tienda.example/x") }, "absoluta" },
        { Valid with { ReturnUrl = new Uri("https://tienda.example/" + new string('a', 250)) }, "255" }
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task Pedido_invalido_no_llega_a_Bancard(BancardSingleBuyRequest request, string expectedHint)
    {
        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(() => Client.SingleBuyAsync(request, TestContext.Current.CancellationToken));
        Assert.Contains(expectedHint, exception.Message);
    }

    [Fact]
    public async Task Zimple_rechaza_additional_data_propio()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => Client.ZimpleSingleBuyAsync(Valid with { AdditionalData = "x" }, "0981123456", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Configuracion_sin_ambiente_ni_claves_falla_con_mensaje()
    {
        var services = new ServiceCollection();
        services.AddBancardServices(_ => { });
        using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<BancardVPosOptions>>().Value);
        Assert.Contains(exception.Failures, f => f.Contains("Environment"));
        Assert.Contains(exception.Failures, f => f.Contains("PublicKey"));
        Assert.Contains(exception.Failures, f => f.Contains("PrivateKey"));
    }
}
