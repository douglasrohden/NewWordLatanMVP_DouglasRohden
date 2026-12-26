# Decisiones técnicas

Qué se eligió, por qué y qué se descartó.

## Hito 1: esqueleto

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **.NET 10**, fijado en `backend/global.json` | Es la versión LTS y ya acumula un año de correcciones, igual que su proveedor de PostgreSQL para EF Core. | .NET 11: es reciente y su proveedor de PostgreSQL solo tiene la versión inicial. No da más tiempo de soporte: ambas terminan el 14/11/2028. |
| **Un solo proyecto de API**, organizado en carpetas | El dominio es pequeño y así el código se recorre rápido. | Separar en tres o cuatro proyectos por capas: más archivos y referencias, sin beneficio a este tamaño. |
| **PostgreSQL 18, con la misma imagen en Compose y en los tests** | Un test verde prueba el mismo motor que usa la aplicación. | SQLite o InMemory: no reproducen igual las transacciones ni la concurrencia. |
| **nginx sirve la web y reenvía `/api`** | El navegador ve un solo origen, así que no hace falta CORS. | Llamar a la API en otro puerto y configurar CORS. |
| **El health check consulta la base de datos** | "Healthy" significa que la API puede trabajar de verdad. Compose lo usa para arrancar la web solo cuando la API está lista; antes de arrancar la API, espera a la base con otro check, `pg_isready`. | Responder siempre 200: diría que todo está bien con la base caída. |
| **Cifrado Kerberos (GSS) de Npgsql desactivado** en `Program.cs` | Npgsql 10 lo intenta primero y las imágenes de .NET no incluyen Kerberos. Es una precaución: hay un reporte abierto de conexiones colgadas en ese caso, aunque no ocurre en todos los entornos ([npgsql#6524](https://github.com/npgsql/npgsql/issues/6524)). | Instalar Kerberos en la imagen: peso extra para algo que no se usa. |
| **xUnit v3** | La v2 está marcada como obsoleta en NuGet. Con el SDK de .NET 10, la v3 necesita la línea `test.runner` de `backend/global.json`. | xUnit v2. |
