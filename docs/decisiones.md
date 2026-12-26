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

## Hito 2: modelo, migración y datos iniciales

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **`CurrentBalance` en el usuario** | La proyección necesita un punto de partida: el dinero que la persona tiene hoy. | Partir de cero: el monto seguro sería casi siempre 0. Conectar el banco: fuera del MVP. |
| **Migraciones aplicadas al arrancar la API** | Un solo comando deja el esquema al día, y siempre por migraciones versionadas. | `EnsureCreated`: crea las tablas sin historial y no permite evolucionarlas. |
| **Datos de ejemplo solo con `SeedDemoData`** | Las contraseñas de prueba son públicas. Compose activa la opción; sin ella no se crea ningún usuario. | Sembrar siempre: dejaría cuentas conocidas en cualquier instalación. |
| **Enums guardados como texto** | Una tabla se entiende con solo leerla y reordenar el enum no cambia datos. | Números: ocupan menos, pero no se explican solos. |
| **`PasswordHasher` de ASP.NET Core** | Viene con el framework: PBKDF2 con sal distinta por usuario. | Escribir un hash propio o sumar otra biblioteca. |
| **Un contenedor PostgreSQL compartido por los tests** | Arranca una sola vez. Los tests que escriben usan sus propios usuarios, así que no se pisan; solo el que detiene la base levanta otro contenedor. | Un contenedor por clase: más lento sin probar nada más. |

## Hito 3: autenticación y roles

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **JWT firmado con una clave simétrica (HS256), válido 8 horas** | Una sola API emite y valida, así que una clave compartida alcanza. | Claves asimétricas o un servidor de identidad: sirven cuando hay varios servicios. |
| **Los controladores exigen sesión salvo lo marcado con `[AllowAnonymous]`** | Olvidar un atributo deja el endpoint cerrado, no abierto. `/api/health` es público porque lo usan Compose y el monitoreo. | Poner `[Authorize]` en cada controlador. |
| **Cada petición comprueba que el usuario siga activo** | Desactivar a alguien surte efecto al instante, sin esperar a que venza su token. Cuesta una consulta corta por petición. | Confiar solo en el token: el usuario desactivado seguiría entrando hasta 8 horas. |
| **Un solo formato de error: ProblemDetails** | `AddProblemDetails` y `UseStatusCodePages` cubren 401, 403 y 404; un manejador convierte los conflictos de la base en 409. Los títulos en español se definen en un único lugar (`ApiErrors`). | Armar la respuesta de error a mano en cada endpoint. |
| **DataAnnotations para validar** | Viene con el framework y `[ApiController]` responde 400 con los errores por campo sin código extra. | FluentValidation: otra dependencia para reglas que aquí son sencillas. |
| **La misma respuesta, y el mismo trabajo, para correo inexistente y contraseña incorrecta** | No revela qué correos están registrados, ni por el mensaje ni por el tiempo de respuesta (se verifica un hash aunque el correo no exista). | Mensajes distintos: más cómodos, pero ayudan a quien prueba cuentas. |
| **La clave del JWT del repositorio es solo de desarrollo** | El comando único debe funcionar sin configurar nada. En un despliegue real se reemplaza con la variable `Jwt__Secret`. | Generar una clave al arrancar: las sesiones se perderían en cada reinicio. |
| **`Microsoft.Bcl.Cryptography` fijado en 10.0.16** | Llega de forma indirecta con el paquete de JWT en una versión con una vulnerabilidad conocida (GHSA-jhxf-6qff-p2jg). | Ignorar el aviso de NuGet. |

## Hito 4: ingresos y validación

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Cada consulta parte de "los ingresos del usuario actual"** (`OwnIncomes`) | El filtro por dueño está en un solo lugar del controlador y no se puede olvidar. | Filtrar en cada método por separado. |
| **Un dato ajeno responde 404, no 403** | No confirma a un extraño que ese registro existe. | 403: revela que el identificador es válido. |
| **Los errores usan el nombre JSON del campo** (`amount`) | La web los ubica junto al campo sin traducir nombres. | Nombres de C# (`Amount`): obligan a convertirlos en el frontend. |
| **Campos opcionales (`?`) con `[Required]` en las peticiones** | Un campo ausente recibe nuestro mensaje en español en vez de tomar un valor por defecto como 0. | Tipos no opcionales: un monto ausente llegaría como 0 con un mensaje menos claro. |

## Hito 5: pagos en cuotas dentro de una transacción

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Transacción explícita en `PaymentCommitmentService`** | El compromiso y sus cuotas se guardan en dos pasos; si el segundo falla, el primero se deshace. El test lo demuestra provocando el fallo después del primer guardado. | Un solo `SaveChanges` con todo: también es atómico, pero no deja ver ni probar el fallo a mitad de camino. |
| **Restricción en la base: el monto de una cuota debe ser mayor que cero** | Es la última defensa si un dato inválido esquiva la validación de la API. Llegó con una segunda migración. | Confiar solo en la validación de entrada. |
| **Cuotas mensuales iguales; la última absorbe los centavos** | Las cuotas siempre suman el total (100 en 3 cuotas: 33,33 + 33,33 + 33,34). | Redondear cada cuota: la suma podría no coincidir con el total. |
| **Pagar una cuota descuenta su monto del saldo** | El saldo es el punto de partida de la proyección: si la cuota desaparece de los pagos futuros, el dinero también tiene que salir. | Solo marcarla como pagada: la proyección mostraría dinero que ya se gastó. |
| **El saldo es un token de concurrencia** | Si dos pagos simultáneos leen el mismo saldo, el segundo recibe 409 en vez de pisar el descuento del primero. | Guardar sin comprobar: se perdería un descuento. |
| **El estado de la cuota también es un token de concurrencia** | Dos peticiones para la misma cuota podían leerla pendiente antes de que la otra guardara, y el saldo se descontaba dos veces. Ahora el `UPDATE` exige que siga pendiente y la segunda recibe 409. | Bloquear la fila al leerla (`SELECT ... FOR UPDATE`): exige SQL propio y una transacción explícita. |
| **Después de crear un pago, su monto, fecha y número de cuotas no se editan** | Recalcular cuotas cuando algunas ya están pagadas abre muchos casos. Para corregirlos se elimina el pago y se crea de nuevo. | Regenerar las cuotas al editar. |

## Hito 6: concurrencia optimista

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Columna `Version` (entero) como token de concurrencia** | Se ve en la tabla y en el JSON, y es fácil de explicar: el `UPDATE` y el `DELETE` exigen la versión que el usuario vio, y cada cambio la sube en uno. | `xmin` de PostgreSQL: funciona, pero es una columna oculta del sistema y más difícil de mostrar en una defensa. |
| **La versión viaja en el cuerpo del `PUT` y en la dirección del `DELETE`** (`?version=3`) | El formulario y la lista ya tienen el dato. Un `DELETE` no lleva cuerpo. | Cabeceras `ETag` / `If-Match`: correctas, pero más piezas para el mismo resultado. |
| **El conflicto responde 409 con el formato único de error** | La web muestra el mensaje y ofrece recargar; nadie pisa el cambio de otro sin saberlo. | "El último gana": se pierden cambios en silencio. |
| **Bloqueo optimista, no pesimista** | Los conflictos son raros (cada persona edita sus propios pagos) y no hay que mantener bloqueos abiertos mientras alguien llena un formulario. | `SELECT ... FOR UPDATE`: bloquea filas durante la edición. |
| **Pagar una cuota también sube la versión del pago** | Una lista o un formulario abiertos antes del pago quedan desactualizados: **Eliminar** y **Guardar cambios** reciben 409. Como pagar no cambia los datos del formulario, **Cargar la versión actual** conserva lo que se estaba escribiendo. | Subir la versión solo al editar: una pestaña antigua podía borrar un pago con una cuota recién pagada. |

## Hito 7: lista paginada, filtrada y ordenada

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Tres sentencias SQL por petición de lista** | Una comprueba que el usuario esté activo. Las otras dos son el `COUNT` y la página. La proyección con `Select` incluye la categoría y el número de cuotas pagadas. El test exige tres sentencias tanto con 1 como con 50 registros. | Cargar las relaciones de cada fila por separado provocaría el problema N+1. |
| **Sin lazy loading** | Ninguna consulta se dispara sola al leer una propiedad; lo que se lee de la base está a la vista en el código. | Proxies de lazy loading: cómodos, pero esconden el N+1. |
| **Orden con desempate por `Id`** | Si dos filas empatan, igual salen siempre en el mismo orden, así que una fila no se repite ni se pierde entre páginas. | Ordenar solo por la columna elegida. |
| **`sortBy` y `sortDir` son enums** | Un valor desconocido recibe 400 con el error en su campo, y no se arma SQL a partir de texto libre. | Recibir el nombre de la columna como texto. |
| **Búsqueda con `ILIKE` y comodines escapados** | No distingue mayúsculas y "%" o "_" se buscan como texto. | `LIKE` sin escapar: "100%" coincidiría con cualquier texto que contenga 100. |
| **Tamaño de página de 1 a 100** | Nadie puede pedir toda la tabla de una vez. | Sin límite. |

## Hito 8: cálculo de la proyección

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **`ForecastService` es código puro** | Recibe la fecha, el saldo, los ingresos y los pagos pendientes, y devuelve el resultado. Sin base de datos ni reloj, se prueba con tests unitarios que tardan milisegundos. | Calcular dentro del controlador o con consultas: difícil de probar y de explicar. |
| **Monto seguro = el saldo más bajo de los 90 días (mínimo cero)** | Gastar X hoy baja en X el saldo de todos los días siguientes; lo máximo que se puede gastar sin que ningún día quede en negativo es el saldo más bajo. | Saldo de hoy menos los pagos del mes: ignora que los ingresos pueden llegar después de los vencimientos. |
| **Semana en riesgo = algún día con saldo bajo cero** | Regla única y fácil de comprobar. Las semanas son bloques de 7 días contados desde hoy. | Semanas de calendario (lunes a domingo): la primera casi siempre quedaría incompleta. Umbral de "saldo bajo": habría que inventar un número. |
| **Un saldo de exactamente cero no es riesgo** | Todos los pagos se cubren. | Tratarlo como riesgo: generaría alertas sin faltante real. |
| **Un pago vencido y pendiente cuenta hoy** | Sigue siendo una deuda. | Ignorarlo: la proyección mostraría dinero que ya está comprometido. |
| **Los ingresos con fecha pasada no cuentan** | Ese dinero ya forma parte del saldo actual que informa el usuario. | Sumarlos: contaría el mismo dinero dos veces. |
| **Un ingreso con fecha de hoy sí se suma** | Se entiende que todavía no llegó; la web avisa que no se incluya al actualizar el saldo. | Contar desde mañana: un sueldo que llega hoy desaparecería de la proyección. |
| **Quincenal = cada 15 días desde la fecha indicada; mensual = mismo día de cada mes** | Reglas simples y predecibles. Si el mes no tiene ese día (31), se usa el último día del mes. | Quincenas de calendario (15 y último día): más reglas para una diferencia de uno o dos días. |
| **Reducción de ingresos** | Para cada ingreso mensual se reduce solo el primer cobro entre hoy y el día 30, ambos inclusive. Para otras frecuencias se reducen los cobros de los días 0 a 29. Un sueldo que empieza dentro de 45 días queda intacto. | Con una ventana fija para los sueldos se pueden reducir dos cobros en febrero o saltarse el próximo en un mes de 31 días. |

## Hito 9: endpoints de proyección y simulador

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **El navegador envía la fecha de hoy (`today`)** | "Hoy" depende de la zona horaria de la persona; el servidor corre en UTC. Si no llega, se usa la fecha UTC. | Zona horaria por usuario en el servidor: más datos y configuración para el mismo resultado. |
| **El simulador reutiliza `ForecastService` y no guarda nada** | Carga los datos reales, agrega en memoria las cuotas de la compra hipotética o reduce los ingresos, y calcula de nuevo. La respuesta trae la proyección actual y la simulada para compararlas. | Guardar un borrador y borrarlo después: riesgo de dejar datos falsos. |
| **La proyección se calcula al consultar** | `ForecastController.LoadAsync` lee el saldo, los ingresos y las cuotas en una transacción corta con `RepeatableRead`. El cálculo de 90 días se hace después de cerrarla. | Con lecturas independientes, pagar 1500 entre dos consultas dejaba la proyección a 30 días en 2700 en vez de 1200. Lo reproduce `Paying_during_a_forecast_never_combines_the_old_balance_with_the_new_installments`. |
| **La compra simulada y la real usan `InstallmentPlanRequest`** | Ambas requieren al menos un centavo por cuota. Un total de 0,05 en 10 cuotas da un error en el campo del monto. | Mantener validaciones distintas permitía simular cuotas de cero que luego era imposible guardar. |
| **El simulador descarta resultados anteriores al editar** | Cada cambio invalida el resultado y las respuestas pendientes. | Mostrar el resultado anterior junto a un monto nuevo podía inducir a tomar una decisión con cifras equivocadas. |
| **"Próximos pagos" = cuotas pendientes de los próximos 30 días, más las vencidas** | Es lo que la persona necesita decidir ahora. "N días" cuenta hoy como el primero: la lista y el saldo a 30 días terminan el mismo día (hoy + 29). | Listar los 90 días: demasiado largo para un panel. |

## Después del hito 9: validación más estricta

Al revisar la API antes de construir las pantallas aparecieron entradas que terminaban en un error 500 o en un mensaje en inglés. Se corrigieron con sus tests (`ErrorFormatTests`).

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Montos con dos decimales como máximo** (`[TwoDecimals]`) | La base guarda dos decimales; un tercero se redondearía en silencio y las cuotas dejarían de sumar el total. | Redondear sin avisar. |
| **Fechas entre los años 2000 y 2100** (`[ReasonableDate]`) | Sumar días o meses a una fecha extrema (año 9999) lanza una excepción, y la API respondía 500. | Sin límite. |
| **Un tipo equivocado en el JSON se informa en su campo y en español** | El framework lo reporta en inglés bajo la ruta `$.campo`; `ApiErrors.TranslateUnreadableBody` lo pasa a `campo`. Cualquier cliente recibe siempre la misma forma de error. | Dejar el mensaje del framework, que además muestra nombres de tipos internos. |
| **`[Range]` con límites decimales (`0.0`, `100.0`) en campos decimales** | Con límites enteros, `[Range]` convierte el valor a entero antes de comparar: 100,4 pasaba como 100 y un número enorme provocaba un 500. | Límites enteros. |
| **La clave del JWT se comprueba al arrancar (mínimo 32 caracteres)** | HS256 necesita 256 bits; es mejor fallar al iniciar que en el primer inicio de sesión. | Descubrirlo cuando alguien intenta entrar. |

## Después del hito 9: reactivar usuarios

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Un administrador también puede reactivar a un usuario** | Desactivar sin poder revertirlo obligaría a tocar la base de datos ante cualquier error. | Solo desactivar, como pedía el enunciado al pie de la letra. |
| **Nadie puede desactivar su propia cuenta** | Siempre queda al menos un administrador activo. | Permitirlo: el sistema podría quedar sin administradores. |

## Después del hito 9: categoría en los ingresos

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Un ingreso puede tener una categoría de tipo Ingreso (opcional)** | Las categorías tienen dos tipos, Ingreso y Pago; sin este vínculo, el tipo Ingreso no se usaría en ningún lado. | Dejar las categorías de ingreso sin uso. |
| **La columna se agregó con una tercera migración y admite nulos** | Los ingresos que ya existían no tienen categoría; una columna obligatoria habría hecho fallar la migración sobre datos reales. | Columna obligatoria con un valor por defecto inventado. |
| **Una categoría en uso no se puede eliminar** (409) | Ni los pagos ni los ingresos quedan apuntando a algo que ya no existe. | Borrar en cascada: eliminaría pagos del usuario sin avisarle. |

## Hito 10: pantallas

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **React con `fetch`, `useState` y un hook propio (`useApi`)** | Son pocas pantallas; todo el manejo de datos cabe en unas decenas de líneas que se pueden explicar. | Una biblioteca de datos o de estado global: más conceptos para un beneficio pequeño. |
| **`react-router` para las secciones** | Cada pantalla tiene su dirección y el botón "atrás" funciona. | Cambiar de vista con una variable de estado. |
| **Gráfico dibujado en SVG, sin biblioteca** | Es un solo tipo de gráfico (una o dos líneas) y así se controla cada detalle. Las cifras principales también están en tablas. | Una biblioteca de gráficos: cientos de KB para una línea. |
| **Token guardado en `localStorage`** | La sesión sobrevive a recargar la página y el código es simple. El riesgo conocido (un script malicioso podría leerlo) se reduce porque React escapa el texto y no hay scripts de terceros. | Cookie `HttpOnly`: más segura, pero exige protección contra CSRF y más configuración. |
| **Los errores de la API se muestran junto a cada campo** | La web usa los mismos nombres de campo que la API, así que no traduce nada. | Un único mensaje general. |
| **Ante un 409 se ofrece "Cargar la versión actual"** | La persona ve que alguien guardó antes y decide con los datos actuales; nada se pisa. | Reintentar solo con la versión nueva: pisaría el cambio del otro. |
| **Fuentes incluidas en la aplicación** (`@fontsource`) | La web no depende de servicios externos. | Cargarlas desde Google Fonts: una petición a terceros en cada visita. |

## Hito 11: datos de ejemplo

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **Fechas relativas al día del primer arranque** | En una base nueva la semana en riesgo se ve siempre, sin importar qué día sea; un test lo comprueba. Para una demostración posterior se empieza de cero (`docker compose down -v`). | Fechas fijas: en pocas semanas quedarían todas en el pasado. |
| **El usuario de ejemplo queda sin margen antes de cobrar** | El alquiler y una cuota vencen antes de que llegue el sueldo. Así se ve una alerta aunque el saldo a 30 días sea positivo. | Con datos sin riesgo la demostración ocultaría la alerta. |
| **Se siembra en una sola transacción y solo si no hay usuarios** | No pueden quedar datos a medias y reiniciar no duplica nada. | Comprobar registro por registro. |

## Revisión final antes de entregar

Una revisión independiente del código y pruebas contra la aplicación en marcha encontraron lo siguiente; se corrigió junto con el pago duplicado (ver hito 5) y la reducción de ingresos (ver hito 8).

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **PostgreSQL 18 sobre Debian** (`postgres:18`) | La imagen Alpine ordena el texto byte a byte: "Zapatos" antes que "agua" y "Útiles" al final. | `postgres:18-alpine`: más liviana, pero ordena mal en español. |
| **Un parámetro vacío en la lista usa su valor por defecto** | `?sortBy=` en un enlace o formulario no es un error. | Responder 400. |
| **El carácter nulo se rechaza en los textos** (`[NoNullCharacter]`) | PostgreSQL no puede guardarlo y la petición terminaba en un error 500. | Limpiarlo sin avisar. |
| **Una petición que el servidor rechaza conserva su código** (por ejemplo, 413) | Antes se convertía en un 500. | Manejador de errores por defecto. |
| **nginx responde el 413 con el formato de la API** | Rechaza los cuerpos de más de 1 MB antes de que lleguen a la API, y respondía con una página HTML en inglés. | Quitar el límite de nginx: los cuerpos enormes llegarían hasta la API. |
| **Las pestañas siguen el inicio y el cierre de sesión** | Comparten la sesión guardada: una pestaña no puede mostrar datos de una persona y actuar como otra. | Una sesión por pestaña: habría que volver a entrar en cada una. |
| **El formulario de saldo envía `previousBalance`** | Si otra pestaña ya descontó una cuota, la API devuelve 409 y la web ofrece recargar. El token de concurrencia de EF Core protege el intervalo entre la lectura en el servidor y la escritura. El campo es opcional para clientes anteriores. | Confiar solo en el token de EF Core dejaba sin proteger el tiempo que el formulario estuvo abierto antes de enviar la petición. |
| **El estado de la base usa el mismo formato de error** | `/api/health` responde `{"status":"Healthy"}` cuando funciona y devuelve 503 con `ProblemDetails` cuando falla la base. | La respuesta de error predeterminada era texto plano. |

## Adaptación a cada pantalla

Una revisión del diseño en ventanas de 320 a 1920 px de ancho: el contenido quedaba pegado a la izquierda en un monitor ancho, y algunas tablas no cabían en un teléfono ni en una ventana mediana con el menú al lado.

| Decisión | Por qué | Alternativa descartada |
| --- | --- | --- |
| **El contenido pregunta cuánto espacio tiene su área, no cuánto mide la ventana** (*container queries*) | Con el menú al lado, una ventana de 1100 px deja el mismo espacio que una tableta. La ventana solo decide una cosa: si el menú va al lado o, con menos de 960 px, detrás del botón **Menú**. | Solo *media queries* por ancho de ventana: cada regla tendría que descontar el menú a mano. |
| **Donde una tabla no cabe, cede columnas; en un teléfono, cada fila pasa a ser un bloque** | Es la misma tabla con otro CSS: los mismos datos y botones, sin dibujar la lista dos veces y sin desplazarla de lado. Las columnas que ceden se resumen en una línea bajo el texto principal, y los títulos para ordenar pasan a ser botones. | Dejar que la tabla se desplace de lado: el monto y los botones quedan fuera de la vista. |
| **El gráfico se dibuja al ancho real de su caja** (`ResizeObserver`) | Las letras conservan su tamaño en un teléfono y no hay que desplazarlo. El cursor, un toque o las flechas del teclado muestran cada día. | Un dibujo de ancho fijo: o se encoge hasta que no se lee, o se desplaza y esconde una parte. |
