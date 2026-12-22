# RugerTek.AspNetCore.BancardVPOS

Paquete NuGet publico: cliente .NET 10 del vPOS 2.0 de Bancard (Paraguay).

## Mapa

- `RugerTek.AspNetCore.BancardVPOS/`: la libreria. API publica en la raiz; protocolo (firmas, JSON, DTO) en `Internal/`.
- `RugerTek.AspNetCore.BancardVPOS.Tests/`: xunit v3. `StagingTests` pega al staging real y se saltea sin
  `BANCARD_STAGING_PUBLIC_KEY` / `BANCARD_STAGING_PRIVATE_KEY`.
- `samples/BancardSample/`: el flujo completo en un `Program.cs`.
- `skills/bancard-vpos/`: skill para agentes que **usan** el paquete; viaja dentro del `.nupkg`.
- `TODO.md`: lo que el paquete no cubre todavia y lo que falta verificar. Leerlo antes de agregar funcionalidad.

## Comandos

```bash
dotnet build -c Release          # warnings como errores
dotnet test --project RugerTek.AspNetCore.BancardVPOS.Tests
dotnet pack RugerTek.AspNetCore.BancardVPOS -c Release -o artifacts
```

## Reglas

- **Repo publico**: nada de claves, tarjetas de prueba ni URLs de clientes. Las claves del ejemplo van en
  user-secrets; las de los tests, en variables de entorno.
- Cada regla del protocolo sale del manual de Bancard o de una medicion en staging; si viene de una medicion,
  anotarla en `skills/bancard-vpos/references/api.md`.
- Montos: `decimal` y `InvariantCulture` siempre (ver `BancardFormat`).
- Un cambio de la API publica actualiza el skill, el README y, si rompe, la tabla "Pasar de 1.x a 2.0" o una nueva.
- Version: la publicada sale del tag `vX.Y.Z` (ver `.github/workflows/release.yml`); `VersionPrefix` del `.csproj` es la de los builds locales y va igual a la proxima a publicar.
