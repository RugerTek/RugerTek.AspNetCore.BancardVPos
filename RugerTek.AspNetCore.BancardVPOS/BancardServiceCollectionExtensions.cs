using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RugerTek.AspNetCore.BancardVPOS.Internal;

namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>Registro del cliente de Bancard en el contenedor de dependencias.</summary>
public static class BancardServiceCollectionExtensions
{
    /// <summary>
    /// Registra <see cref="IBancardVPos"/> con su propio <see cref="HttpClient"/> (timeout de 30 s) y valida
    /// <see cref="BancardVPosOptions"/> al arrancar.
    /// </summary>
    /// <returns>
    /// El builder del cliente HTTP, para engancharle lo que el proyecto necesite. Por ejemplo, un handler que
    /// guarde cada pedido y respuesta como evidencia ante disputas:
    /// <code>
    /// services.AddBancardServices(o => configuration.GetSection("Bancard").Bind(o))
    ///         .AddHttpMessageHandler&lt;MiLogDeBancard&gt;();
    /// </code>
    /// </returns>
    public static IHttpClientBuilder AddBancardServices(
        this IServiceCollection services,
        Action<BancardVPosOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        // Cada regla falla por separado y .NET junta todos los mensajes en una sola excepcion al arrancar.
        services.AddOptions<BancardVPosOptions>()
            .Configure(configure)
            .Validate(o => !string.IsNullOrWhiteSpace(o.PublicKey), "Bancard: falta PublicKey (portal de comercios de Bancard, una por ambiente).")
            .Validate(o => !string.IsNullOrWhiteSpace(o.PrivateKey), "Bancard: falta PrivateKey (portal de comercios de Bancard, una por ambiente).")
            .Validate(
                o => o.Environment is BancardEnvironment.Staging or BancardEnvironment.Production,
                "Bancard: falta Environment. Configuralo en \"Staging\" o \"Production\"; no tiene valor por defecto a proposito.")
            .ValidateOnStart();

        return services.AddHttpClient<IBancardVPos, BancardVPosClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<BancardVPosOptions>>().Value;
            client.BaseAddress = BancardUrls.ApiBase(options.Environment);
            client.Timeout = TimeSpan.FromSeconds(30);
        });
    }
}
