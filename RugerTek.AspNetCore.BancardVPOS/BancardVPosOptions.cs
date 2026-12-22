namespace RugerTek.AspNetCore.BancardVPOS;

/// <summary>
/// Configuracion del cliente. Las claves se sacan del portal de comercios de Bancard
/// (https://comercios.bancard.com.py), que tiene un juego para staging y otro para produccion.
/// Se valida al arrancar la aplicacion: una clave vacia o un <see cref="Environment"/> sin elegir
/// frenan el arranque con un mensaje que dice que falta.
/// </summary>
public sealed class BancardVPosOptions
{
    /// <summary>Clave publica del comercio (32 caracteres). Viaja en claro en cada pedido.</summary>
    public string PublicKey { get; set; } = "";

    /// <summary>
    /// Clave privada del comercio. Nunca viaja: solo se usa para firmar (md5) cada pedido y para validar
    /// el aviso de confirmacion. Puede contener simbolos como <c>$</c>; en una terminal va entre comillas simples.
    /// </summary>
    public string PrivateKey { get; set; } = "";

    /// <summary>
    /// Contra que vPOS se habla. No tiene valor por defecto a proposito: olvidarse de configurarlo en
    /// produccion mandaria los cobros a staging, y al reves cobraria de verdad en desarrollo.
    /// </summary>
    public BancardEnvironment Environment { get; set; }
}

/// <summary>Ambiente del vPOS de Bancard.</summary>
public enum BancardEnvironment
{
    /// <summary><c>https://vpos.infonet.com.py:8888</c>. Requiere salida al puerto 8888.</summary>
    Staging = 1,

    /// <summary><c>https://vpos.infonet.com.py</c>. Se habilita despues de la certificacion del comercio.</summary>
    Production = 2
}
