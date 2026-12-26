# Horizonte

Aplicación de planificación financiera para registrar ingresos y pagos futuros y estimar el saldo diario de los próximos 90 días.

Manual para quien usa la aplicación: [MANUAL.md](MANUAL.md). Decisiones técnicas: [docs/decisiones.md](docs/decisiones.md).

**Demo en línea:** https://new-word-latan-mvp-douglas-rohden.vercel.app/ (entra con los [usuarios de prueba](#cómo-ejecutarlo)). La web y la API (.NET en un contenedor) corren en Vercel, con PostgreSQL en Neon. La primera visita después de un rato sin uso puede tardar unos segundos. Es un entorno de prueba, no de producción: cualquiera puede entrar con las cuentas de ejemplo y cambiar los datos. Para evaluar el proyecto completo, usa `docker compose up --build`.

## Qué problema resuelve

El objetivo es detectar problemas de liquidez antes de un vencimiento. Por ejemplo, el saldo de fin de mes puede ser positivo aunque no alcance para pagar el alquiler antes del próximo sueldo.

Horizonte responde cuatro preguntas:

- ¿Cuánto dinero tendré cada día de los próximos 90 días?
- ¿Cuánto puedo gastar hoy sin comprometer los pagos que vienen?
- ¿Qué semanas tienen riesgo de quedarse sin dinero?
- ¿Qué pasa si compro algo en cuotas o si este mes gano menos?

## Qué incluye el MVP

- Cuentas con dos roles (Usuario y Administrador) y acceso con token.
- Ingresos únicos o recurrentes (semanales, cada 15 días, mensuales).
- Pagos en cuotas mensuales, con prioridad y categoría; marcar cuotas como pagadas.
- Lista de pagos paginada, filtrada y ordenada en el servidor.
- Panel con saldo proyectado a 30, 60 y 90 días, monto seguro, próximos pagos y alertas.
- Línea de tiempo de 90 días (gráfico y tabla) y simulador que no guarda nada.
- Para administradores: categorías y activación o desactivación de usuarios.

## Qué quedó para después

- Conexión con bancos, aplicación móvil, funciones de inteligencia artificial, varias monedas y uso compartido en pareja.
- Registro de usuarios y cambio de contraseña desde la web (hoy las cuentas se crean con los datos iniciales).
- Deshacer una cuota marcada como pagada por error.
- Editar el monto o las fechas de un pago ya creado.
- Pagos recurrentes sin fin (hoy se anotan como un número de cuotas, hasta 60).
- Un despliegue de producción real. La demo en línea es solo un entorno de prueba: faltan el registro de usuarios, el cambio de contraseña, cuentas propias en lugar de las de ejemplo y copias de seguridad.

## Cómo ejecutarlo

Requisito: Docker con Docker Compose. Desde la raíz del repositorio:

```bash
docker compose up --build
```

Ese comando levanta la base de datos, la API y la web, aplica las migraciones y carga datos de ejemplo.

| Qué | Dónde |
| --- | --- |
| Aplicación web | <http://localhost:3000> |
| Estado de la API y la base de datos | <http://localhost:8080/api/health> |
| PostgreSQL | `localhost:5433`, usuario `horizonte`, contraseña `horizonte_dev` |

Usuarios de prueba:

| Rol | Correo | Contraseña |
| --- | --- | --- |
| Admin | `admin@horizonte.local` | `Admin123!` |
| Usuario | `usuario@horizonte.local` | `Usuario123!` |

Las cuentas de ejemplo son públicas y se usan tanto en Docker como en la demo. No introduzcas datos financieros personales. La clave JWT del repositorio es de desarrollo; al desplegar se debe configurar una clave distinta.

Los datos de ejemplo se calculan desde el primer arranque. Para reiniciar una instalación local de prueba, puedes borrar su volumen de PostgreSQL. Este comando elimina los datos locales; no lo ejecutes si quieres conservarlos:

```bash
docker compose down -v
```

## Cómo ejecutar los tests

Requisitos: SDK de .NET 10 y Docker en marcha. Los tests de integración levantan un PostgreSQL real con Testcontainers.

```bash
cd backend
dotnet test
```

El proyecto `Horizonte.UnitTests` prueba el cálculo de la proyección sin base de datos; `Horizonte.IntegrationTests` prueba la API completa.

## Cómo desarrollar sin reconstruir contenedores

Requisitos: SDK de .NET 10, Node 22.22 o superior y Docker para la base de datos.

Si la aplicación completa está en marcha, detenla antes con `docker compose down`: usa los mismos puertos (3000 y 8080). Luego abre tres terminales en la raíz del repositorio, una para cada bloque:

```bash
docker compose up db
```

```bash
cd backend
dotnet watch --project src/Horizonte.Api
```

```bash
cd frontend
npm install
npm run dev
```

La web queda en <http://localhost:3000> y se actualiza al guardar cambios.

Para crear una migración nueva después de cambiar el modelo:

```bash
cd backend
dotnet tool restore
dotnet ef migrations add NombreDelCambio --project src/Horizonte.Api -o Data/Migrations
```

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `backend/src/Horizonte.Api` | API en ASP.NET Core con EF Core: `Domain` (modelo), `Forecasting` (cálculo), `Controllers`, `Services`, `Data` (contexto, migraciones, datos iniciales), `Auth`, `Errors`, `Validation` |
| `backend/tests` | Tests unitarios y de integración (xUnit) |
| `frontend` | Interfaz en React, Vite y TypeScript; nginx la sirve en Docker |
| `docs` | Decisiones técnicas y capturas del manual |

## Punto del núcleo → dónde se demuestra

Las rutas parten de `backend/`, salvo las marcadas como *raíz*. `API` es `src/Horizonte.Api` e `IT` es `tests/Horizonte.IntegrationTests`.

| Punto principal | Código | Test que lo demuestra |
| --- | --- | --- |
| 1. Transacción en dos tablas | `API/Services/PaymentCommitmentService.cs` (`CreateAsync`) | `IT/PaymentCommitmentTests.cs`: `Failure_while_saving_the_installments_leaves_nothing_saved`; `IT/PaymentAtomicityTests.cs`: `Failure_in_the_middle_of_the_create_request_leaves_nothing_saved` |
| 2. Concurrencia optimista (409) | `API/Controllers/PaymentCommitmentsController.cs` (`Update`, `Delete`), `API/Services/PaymentCommitmentService.cs` (`PayInstallmentAsync`), `API/Data/HorizonteDbContext.cs` (tokens), `API/Errors/ApiErrors.cs` (`ConflictExceptionHandler`) | `IT/PaymentCommitmentTests.cs`: `Second_update_with_the_same_version_gets_409`, `Delete_with_an_old_version_gets_409_and_keeps_the_payment`, `Delete_with_the_version_from_before_a_payment_gets_409`, `A_payment_that_read_the_installment_before_another_one_paid_it_saves_nothing`; `IT/PaymentAtomicityTests.cs`: `A_payment_that_read_the_balance_before_another_one_changed_it_saves_nothing` |
| 3. Lista paginada, filtrada y ordenada sin N+1 | `API/Controllers/PaymentCommitmentsController.cs` (`List`) | `IT/PaymentCommitmentListTests.cs`: `Runs_the_same_number_of_sql_statements_with_1_and_with_50_records`, `Returns_the_requested_page_and_the_total`, `Filters_by_text_category_and_priority`, `Sorts_on_the_server_in_both_directions`, `Sorts_text_the_way_a_person_expects`, `Blank_parameters_use_the_defaults` |
| 4. Un solo formato de error con errores por campo | `API/Errors/ApiErrors.cs`; DataAnnotations en las clases de petición de `API/Controllers` (`IncomeRequest`, `CreatePaymentCommitmentRequest`, ...) y validadores propios en `API/Validation` | `IT/ErrorFormatTests.cs`: `A_value_that_cannot_be_read_gets_an_error_on_its_field`, `Error_messages_are_in_spanish`, `Unknown_route_gets_404_in_the_same_format`; `IT/IncomeTests.cs`: `Empty_form_gets_one_error_per_field` |
| 5. JWT con dos roles y aislamiento | `API/Auth/JwtTokens.cs`, `[Authorize(Roles = ...)]` en `CategoriesController` y `UsersController`; aislamiento: cada consulta parte de los datos del usuario (`OwnIncomes`, `OwnCommitments`, `ForecastController`, `PaymentCommitmentService.PayInstallmentAsync`) | `IT/AdminOnlyTests.cs`: `Regular_user_gets_403`, `Admin_can_create_rename_and_delete_a_category`; `IT/AuthTests.cs`: `Deactivated_user_loses_access_even_with_a_valid_token`; `IT/IncomeTests.cs`: `Another_user_cannot_see_change_or_delete_it`; `IT/PaymentCommitmentTests.cs`: `Another_user_cannot_see_change_pay_or_delete_it` |
| 6. Esquema solo por migraciones | `API/Data/Migrations`, `API/Program.cs` (`MigrateAsync`) | `IT/DatabaseTests.cs`: `Schema_comes_from_migrations_and_matches_the_model` |
| 7. Integración con PostgreSQL real | `IT/ApiFactory.cs` (Testcontainers, misma imagen que Compose) | Todos los de `IT`, incluido el flujo de la proyección en `IT/ForecastTests.cs`: `Builds_the_90_day_forecast_from_saved_incomes_and_installments` |
| 8. Un solo comando | `docker-compose.yml` y `frontend/Dockerfile` (*raíz*), `API/Dockerfile`, `API/Data/DemoData.cs` | `IT/DatabaseTests.cs`: `Sample_data_shows_a_risk_week_for_the_test_user`, `Seed_creates_one_user_per_role_and_runs_only_once`; `IT/AuthTests.cs`: `Test_users_can_log_in`. El comando se comprueba ejecutándolo desde cero |

La regla central está en `API/Forecasting/ForecastService.cs` y sus casos límite en `tests/Horizonte.UnitTests/ForecastServiceTests.cs`.

Para reproducir el conflicto, abre el mismo pago en dos pestañas antes de editarlo. Guarda una descripción distinta en cada una. La segunda petición recibe un 409. Al pulsar **Cargar la versión actual** verás el cambio de la primera pestaña. Al eliminar pasa lo mismo: si la lista de una pestaña muestra una versión anterior, **Eliminar** no borra el pago y avisa. La versión también cambia al pagar una cuota, para evitar que una lista desactualizada permita borrar un pago que acaba de cambiar.

La prueba del listado cuenta **tres sentencias SQL por petición**, tanto con 1 como con 50 pagos. Una comprueba que el usuario siga activo, otra cuenta los resultados y la tercera obtiene la página con las categorías y el número de cuotas pagadas.

## Decisiones principales

| Decisión | Por qué |
| --- | --- |
| Un solo proyecto de API, organizado en carpetas | El dominio es pequeño; se recorre rápido y se explica fácil. |
| `ForecastService` puro (sin base de datos ni reloj) | Permite probar el cálculo con fechas y datos fijos sin iniciar PostgreSQL. |
| «30 días» cuenta hoy como el primero | El saldo a 30 días y los próximos pagos terminan el mismo día (hoy + 29); 60 y 90 días siguen la misma regla. |
| Monto seguro = el mayor entre cero y el saldo mínimo de los 90 días | Gastar X hoy baja en X el saldo de todos los días siguientes. Si ya hay un día en negativo, el panel muestra cero y una alerta. |
| Lectura de la proyección con `RepeatableRead` | El saldo, los ingresos y las cuotas corresponden al mismo instante aunque se pague una cuota durante la consulta. |
| El usuario informa su saldo actual | La proyección necesita un punto de partida y no hay conexión bancaria. |
| Concurrencia con una columna `Version` | Se ve en la tabla y en el JSON; el `UPDATE` y el `DELETE` exigen la versión que se vio. |
| Todos los controladores exigen sesión salvo `[AllowAnonymous]` (`/api/health` es público) | Olvidar un atributo deja el endpoint cerrado, no abierto. |
| Un solo formato de error (ProblemDetails) y DataAnnotations | La web puede mostrar cada error junto a su campo. |
| nginx sirve la web y reenvía `/api` | Un solo origen: no hace falta CORS. |

El detalle de cada una y las alternativas descartadas están en [docs/decisiones.md](docs/decisiones.md).

## Uso de IA

**Claude Code (Anthropic)** se usó para planificar los hitos, escribir código, pruebas y documentación, revisar el resultado con agentes independientes y probar la aplicación en Docker.

**Codex (OpenAI)** se usó para contrastar la aplicación con el enunciado, reproducir y corregir errores de concurrencia y validación, añadir pruebas de regresión y verificar los flujos en Docker y en el navegador.

### Algo que la IA propuso y corregí

Un ejemplo fue la estructura del repositorio. La IA creó la API, las pruebas y los archivos de .NET (`src/`, `tests/`, la solución y `global.json`) sueltos en la raíz, junto a `frontend/`. Pedí que todo el backend quedara en una carpeta `backend/`, separado de la interfaz, y la IA movió los archivos. Con esa estructura, `docker compose up --build` levanta todo desde la raíz y las pruebas se ejecutan desde `backend/`.
