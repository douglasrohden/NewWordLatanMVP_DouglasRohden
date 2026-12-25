# Horizonte

Planificador financiero que mira hacia adelante: reúne los ingresos esperados y los pagos futuros para que ningún vencimiento te tome por sorpresa.

> **Estado:** en construcción, por hitos. El hito 1 (esqueleto) está escrito; falta probarlo con Docker. Ver [Avance](#avance).

## Qué problema resuelve

Las aplicaciones de presupuesto suelen mirar hacia atrás: clasifican lo que ya se gastó. Una persona o familia con ingresos fijos o irregulares necesita lo contrario: saber hoy si podrá cubrir lo que vence en las próximas semanas.

Al terminar el MVP, Horizonte responderá cuatro preguntas:

- ¿Cuánto dinero tendré cada día de los próximos 90 días?
- ¿Cuánto puedo gastar hoy sin comprometer los pagos que vienen?
- ¿Qué semanas tienen riesgo de quedarse sin dinero?
- ¿Qué pasa si compro algo en cuotas o si este mes gano menos?

## Cómo ejecutarlo

Requisito: Docker con Docker Compose. Desde la raíz del repositorio:

```bash
docker compose up --build
```

| Qué | Dónde |
| --- | --- |
| Aplicación web | <http://localhost:3000> |
| Estado de la API y la base de datos | <http://localhost:8080/api/health> |
| PostgreSQL | `localhost:5433`, usuario `horizonte`, contraseña `horizonte_dev` (solo para uso local) |

Para empezar de cero, borrando los datos:

```bash
docker compose down -v
```

## Cómo ejecutar los tests

Requisitos: SDK de .NET 10 y Docker en marcha. Los tests de integración levantan un PostgreSQL real con Testcontainers.

```bash
cd backend
dotnet test
```

## Cómo desarrollar sin reconstruir contenedores

Requisitos: SDK de .NET 10, Node 22.12 o superior y Docker para la base de datos.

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

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `backend` | API en ASP.NET Core con EF Core (`src/Horizonte.Api`) y sus tests de integración (`tests/Horizonte.IntegrationTests`) |
| `frontend` | Interfaz en React, Vite y TypeScript; nginx la sirve en Docker |
| `docs` | [Decisiones técnicas](docs/decisiones.md) |

## Avance

- [ ] 1. Esqueleto: solución, Docker Compose y health check (escrito; falta probarlo con Docker)
- [ ] 2. Modelo, primera migración, categorías y usuarios de prueba
- [ ] 3. Autenticación JWT con dos roles
- [ ] 4. Ingresos con validación y formato único de error
- [ ] 5. Pagos en cuotas dentro de una transacción
- [ ] 6. Concurrencia optimista
- [ ] 7. Lista paginada, filtrada y ordenada en el servidor
- [ ] 8. Cálculo de la proyección a 90 días
- [ ] 9. Endpoints de proyección y simulador
- [ ] 10. Pantallas del frontend
- [ ] 11. Datos de ejemplo realistas
- [ ] 12. Documentación completa y manual de usuario
- [ ] 13. Revisión final desde cero
