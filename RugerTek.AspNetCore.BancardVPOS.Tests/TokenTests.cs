using RugerTek.AspNetCore.BancardVPOS.Internal;

namespace RugerTek.AspNetCore.BancardVPOS.Tests;

/// <summary>Firmas del manual. Los valores esperados salen de <c>printf '%s' '...' | md5</c>, no de este codigo.</summary>
public class TokenTests
{
    private const string Key = TestClient.PrivateKey;

    [Fact]
    public void Firmas_coinciden_con_md5_calculado_aparte()
    {
        Assert.Equal("2784c451299067a5d7e644376cae59ed", BancardTokens.SingleBuy(Key, 12313, "10100.00", "PYG"));
        Assert.Equal("4b5097072b0578907f218ab4898a5430", BancardTokens.Confirm(Key, 12313, "10100.00", "PYG"));
        Assert.Equal("f0c94cf4fdb6a87324e1118f08b683d8", BancardTokens.GetConfirmation(Key, 12313));
        Assert.Equal("6a1657a61932a8dfe6913bf3743bfcb3", BancardTokens.Rollback(Key, 12313));
        Assert.Equal("3f6f349fe1b481c4d0a8341de16ade37", BancardTokens.CardsNew(Key, cardId: 7, userId: 12));
        Assert.Equal("1c59f0b5fa469abe464976e394b9140f", BancardTokens.UserCards(Key, 12));
        Assert.Equal("ea5e6ff661b2dbbf74d2f4822313b0a0", BancardTokens.Charge(Key, 12313, "10100.00", "PYG", "alias-1"));
        Assert.Equal("91408a825cd58ef1fe04cb9632419d1e", BancardTokens.DeleteCard(Key, 12, "alias-1"));
    }

    [Theory]
    [InlineData("es-PY")]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void El_monto_va_con_punto_en_cualquier_cultura(string culture)
    {
        using var _ = TestCulture.Use(culture);
        Assert.Equal("10100.00", BancardFormat.Amount(10100m));
        Assert.Equal("1234567.50", BancardFormat.Amount(1234567.5m));
    }

    [Fact]
    public void La_comparacion_acepta_mayusculas_y_rechaza_null()
    {
        var token = BancardTokens.Confirm(Key, 1, "1.00", "PYG");
        Assert.True(BancardTokens.Matches(token, token.ToUpperInvariant()));
        Assert.False(BancardTokens.Matches(token, null));
        Assert.False(BancardTokens.Matches(token, "corto"));
    }
}
