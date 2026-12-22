using System.Net;

namespace RugerTek.AspNetCore.BancardVPOS.Tests;

/// <summary>Respuestas copiadas de staging (2026-12-17/18) y del manual 1.25.1.</summary>
public class ClientTests
{
    [Fact]
    public async Task SingleBuy_manda_json_con_punto_cancel_url_y_atributos_extra()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """{"status":"success","process_id":"IldqAhfrjL0fOFpR-N28"}""");
        using (TestCulture.Use("es-PY"))
        {
            var process = await test.Client.SingleBuyAsync(TestClient.ValidRequest, TestContext.Current.CancellationToken);
            Assert.Equal("IldqAhfrjL0fOFpR-N28", process.ProcessId);
        }

        Assert.Equal("https://vpos.infonet.com.py:8888/vpos/api/0.3/single_buy", test.Handler.LastRequest?.RequestUri?.ToString());
        Assert.Equal("application/json", test.Handler.LastRequest?.Content?.Headers.ContentType?.MediaType);

        Assert.Contains($"\"public_key\":\"{TestClient.PublicKey}\"", test.Handler.LastBody);
        var operation = test.Handler.LastOperation();
        Assert.Equal("10100.00", operation.GetProperty("amount").GetString());
        Assert.Equal(12313, operation.GetProperty("shop_process_id").GetInt64());
        Assert.Equal("2784c451299067a5d7e644376cae59ed", operation.GetProperty("token").GetString());
        Assert.Equal("https://tienda.example/pago/resultado?id=12313", operation.GetProperty("cancel_url").GetString());
        Assert.Equal(4, operation.GetProperty("extra_response_attributes").GetArrayLength());
        Assert.False(operation.TryGetProperty("additional_data", out _));
        Assert.False(operation.TryGetProperty("zimple", out _));
    }

    [Fact]
    public async Task Id_repetido_tira_BancardApiException_con_la_clave()
    {
        var test = TestClient.Responding(
            HttpStatusCode.Forbidden,
            """{"status":"error","messages":[{"level":"error","key":"InvalidOperationError","dsc":"Validation failed: Shop process has already been taken"}]}""");

        var exception = await Assert.ThrowsAsync<BancardApiException>(() => test.Client.SingleBuyAsync(TestClient.ValidRequest, TestContext.Current.CancellationToken));
        Assert.Equal("InvalidOperationError", exception.Key);
        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
        Assert.Contains("already been taken", exception.Message);
    }

    [Fact]
    public async Task Pagina_html_del_firewall_con_200_es_un_error_claro()
    {
        var test = TestClient.Responding(
            HttpStatusCode.OK,
            "<html><head><title>Request Rejected</title></head><body>The requested URL was rejected.</body></html>",
            "text/html");

        var exception = await Assert.ThrowsAsync<BancardUnexpectedResponseException>(
            () => test.Client.GetConfirmationAsync(12313, TestContext.Current.CancellationToken));
        Assert.Contains("firewall", exception.Message);
        Assert.Contains("Request Rejected", exception.ResponseSnippet);
    }

    [Fact]
    public async Task Consulta_aprobada_acepta_numeros_como_texto_y_texto_como_numero()
    {
        // Como en el manual: shop_process_id como texto, amount como numero; extra_attributes como en su ejemplo.
        var test = TestClient.Responding(HttpStatusCode.OK, """
            {"status":"success","confirmation":{"token":"x","shop_process_id":"12313","response":"S",
             "response_details":"respuesta S","extended_response_description":null,"currency":"PYG","amount":10100,
             "authorization_number":"123456","ticket_number":"123456789123456","response_code":"00",
             "response_description":"Transaccion aprobada.",
             "security_information":{"customer_ip":"1.2.3.4","card_source":"L","card_country":"PARAGUAY","version":"0.3","risk_index":0},
             "extra_attributes":{"payment_card_type":"debit","payment_card_brand":"VS","payment_masked_card_number":"490786******0016","payment_origin":"VPOS-FORM"}}}
            """);

        var result = await test.Client.GetConfirmationAsync(12313, TestContext.Current.CancellationToken);

        Assert.Equal(BancardPaymentState.Approved, result.State);
        var confirmation = Assert.IsType<BancardConfirmation>(result.Confirmation);
        Assert.Equal(12313, confirmation.ShopProcessId);
        Assert.Equal(10100m, confirmation.Amount);
        Assert.Equal(0, confirmation.SecurityInformation?.RiskIndex);
        Assert.Equal("debit", confirmation.ExtraAttributes?.PaymentCardType);

        Assert.Equal("f0c94cf4fdb6a87324e1118f08b683d8", test.Handler.LastOperation().GetProperty("token").GetString());
    }

    [Fact]
    public async Task Consulta_rechazada_no_es_aprobada()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """
            {"status":"success","confirmation":{"shop_process_id":12313,"response":"N","currency":"PYG","amount":"10100.00",
             "response_code":"51","response_description":"Insuficiencia de fondos"}}
            """);

        var result = await test.Client.GetConfirmationAsync(12313, TestContext.Current.CancellationToken);

        Assert.Equal(BancardPaymentState.Rejected, result.State);
        Assert.Equal("Insuficiencia de fondos", result.Confirmation?.ResponseDescription);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "PaymentNotFoundError", BancardPaymentState.NotPaidYet)]
    [InlineData(HttpStatusCode.UnprocessableEntity, "AlreadyRollbackedError", BancardPaymentState.RolledBack)]
    [InlineData(HttpStatusCode.NotFound, "BuyNotFoundError", BancardPaymentState.NotFound)]
    public async Task Consulta_traduce_los_errores_que_son_estados(HttpStatusCode status, string key, BancardPaymentState expected)
    {
        var test = TestClient.Responding(status, $$"""{"status":"error","messages":[{"level":"error","key":"{{key}}","dsc":"..."}]}""");

        var result = await test.Client.GetConfirmationAsync(12313, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.State);
        Assert.Null(result.Confirmation);
        Assert.Equal(key, result.Message?.Key);
    }

    [Fact]
    public async Task Consulta_con_clave_equivocada_tira()
    {
        var test = TestClient.Responding(
            HttpStatusCode.Forbidden,
            """{"status":"error","messages":[{"level":"error","key":"InvalidTokenError","dsc":"Invalid token"}]}""");

        var exception = await Assert.ThrowsAsync<BancardApiException>(() => test.Client.GetConfirmationAsync(12313, TestContext.Current.CancellationToken));
        Assert.Equal("InvalidTokenError", exception.Key);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"status":"success","messages":[{"level":"info","key":"RollbackSuccessful","dsc":"ok"}]}""", BancardRollbackOutcome.RolledBack)]
    [InlineData(HttpStatusCode.NotFound, """{"status":"error","messages":[{"level":"error","key":"PaymentNotFoundError","dsc":"..."}]}""", BancardRollbackOutcome.NothingToRollBack)]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"status":"error","messages":[{"level":"error","key":"AlreadyRollbackedError","dsc":"..."}]}""", BancardRollbackOutcome.AlreadyRolledBack)]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"status":"error","messages":[{"level":"error","key":"TransactionAlreadyConfirmed","dsc":"..."}]}""", BancardRollbackOutcome.AlreadySettled)]
    [InlineData(HttpStatusCode.NotFound, """{"status":"error","messages":[{"level":"error","key":"BuyNotFoundError","dsc":"..."}]}""", BancardRollbackOutcome.NotFound)]
    public async Task Rollback_traduce_cada_respuesta(HttpStatusCode status, string body, BancardRollbackOutcome expected)
    {
        var test = TestClient.Responding(status, body);

        var result = await test.Client.RollbackAsync(12313, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal("6a1657a61932a8dfe6913bf3743bfcb3", test.Handler.LastOperation().GetProperty("token").GetString());
    }

    [Fact]
    public async Task Rollback_con_falla_de_comunicacion_de_Bancard_tira()
    {
        var test = TestClient.Responding(
            HttpStatusCode.InternalServerError,
            """{"status":"error","messages":[{"level":"error","key":"PosCommunicationError","dsc":"..."}]}""");

        var exception = await Assert.ThrowsAsync<BancardApiException>(() => test.Client.RollbackAsync(12313, TestContext.Current.CancellationToken));
        Assert.Equal("PosCommunicationError", exception.Key);
    }

    [Fact]
    public async Task Zimple_manda_el_celular_en_additional_data()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """{"status":"success","process_id":"abc"}""");

        await test.Client.ZimpleSingleBuyAsync(TestClient.ValidRequest, " 0981123456 ", TestContext.Current.CancellationToken);

        var operation = test.Handler.LastOperation();
        Assert.Equal("0981123456", operation.GetProperty("additional_data").GetString());
        Assert.Equal("S", operation.GetProperty("zimple").GetString());
    }

    [Fact]
    public async Task Charge_lee_la_respuesta_en_operation()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """
            {"operation":{"token":"x","process_id":null,"shop_process_id":"12313","response":"S","currency":"PYG","amount":10100,
             "authorization_number":"123456","response_code":"00","response_description":"Transaccion aprobada."}}
            """);

        var confirmation = await test.Client.ChargeAsync(
            new BancardChargeRequest { ShopProcessId = 12313, Amount = 10100m, AliasToken = "alias-1" },
            TestContext.Current.CancellationToken);

        Assert.True(confirmation.IsApproved);
        Assert.Equal(10100m, confirmation.Amount);
    }

    [Fact]
    public async Task Charge_que_pide_3DS_avisa_que_no_esta_soportado()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """{"operation":{"token":null,"process_id":"i5fn*lx6niQel0QzWK1g","shop_process_id":null,"response":null}}""");

        await Assert.ThrowsAsync<NotSupportedException>(() => test.Client.ChargeAsync(
            new BancardChargeRequest { ShopProcessId = 12313, Amount = 10100m, AliasToken = "alias-1" },
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Tarjetas_del_usuario()
    {
        var test = TestClient.Responding(HttpStatusCode.OK, """
            {"status":"success","cards":[{"alias_token":"c899","card_masked_number":"5418********0014","expiration_date":"08/30",
             "card_brand":"Mastercard","card_id":1,"card_type":"credit"}]}
            """);

        var cards = await test.Client.GetUserCardsAsync(12, TestContext.Current.CancellationToken);

        var card = Assert.Single(cards);
        Assert.Equal(1, card.CardId);
        Assert.Equal("https://vpos.infonet.com.py:8888/vpos/api/0.3/users/12/cards", test.Handler.LastRequest?.RequestUri?.ToString());
    }

    [Theory]
    [InlineData(BancardEnvironment.Staging, "https://vpos.infonet.com.py:8888/checkout/javascript/dist/bancard-checkout-4.0.0.js")]
    [InlineData(BancardEnvironment.Production, "https://vpos.infonet.com.py/checkout/javascript/dist/bancard-checkout-4.0.0.js")]
    public void El_script_del_iframe_es_el_del_ambiente(BancardEnvironment environment, string expected)
    {
        var client = TestClient.Build(o =>
        {
            o.PublicKey = "a";
            o.PrivateKey = "b";
            o.Environment = environment;
        });

        Assert.Equal(expected, client.CheckoutScriptUrl.ToString());
    }
}
