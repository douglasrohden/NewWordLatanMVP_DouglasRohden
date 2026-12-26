# Manual de Horizonte

## Para qué sirve

Horizonte te ayuda a mirar hacia adelante. Anotas el dinero que esperas recibir y los pagos que vienen, y la aplicación calcula **cuánto vas a tener cada día de los próximos 90 días**. Con eso te dice:

- cuánto puedes gastar hoy sin quedarte corto más adelante;
- qué semanas te van a faltar fondos;
- qué pasa si compras algo en cuotas o si un mes ganas menos.

Horizonte no se conecta con tu banco: trabaja con lo que tú anotas.

## Cómo entrar

1. Abre el navegador (Chrome, Edge o Firefox).
2. Escribe la dirección donde está instalada la aplicación. Si la instalaron en tu propia computadora, es <http://localhost:3000>.
3. Escribe tu correo y tu contraseña y pulsa **Entrar**.

![Pantalla para entrar](docs/screenshots/01-entrar.png)

Para probar la aplicación hay dos cuentas de ejemplo (solo sirven en una instalación de prueba):

| Tipo de cuenta | Correo | Contraseña |
| --- | --- | --- |
| Usuario | `usuario@horizonte.local` | `Usuario123!` |
| Administrador | `admin@horizonte.local` | `Admin123!` |

La sesión dura 8 horas. Para salir antes, pulsa **Salir** en el menú. Las cuentas se crean al instalar la aplicación: desde la pantalla no se pueden crear usuarios nuevos ni cambiar contraseñas.

### En un teléfono o en una ventana estrecha

Horizonte se acomoda al tamaño de la pantalla:

- El menú se guarda. Pulsa **Menú**, arriba a la derecha, para abrirlo. Se cierra al elegir una sección, con **Cerrar** o al tocar fuera de él.
- Las listas muestran cada fila como un bloque, con los mismos datos y los mismos botones.

![Horizonte en un teléfono](docs/screenshots/13-telefono.png)

## El Panel: lo primero que ves

![El panel](docs/screenshots/02-panel.png)

- **Monto seguro de hoy:** lo máximo que puedes gastar hoy sin que tu dinero quede bajo cero ningún día de los próximos 90. Si dice $0.00, no te queda margen: algún día tu saldo llega a cero o queda en negativo. Si queda en negativo, lo verás en **Alertas de riesgo**.
- **Saldo actual:** el dinero que tienes hoy. Es el punto de partida de todos los cálculos.
- **Saldo proyectado a 30, 60 y 90 días:** cuánto tendrás al terminar cada plazo. Hoy cuenta como el primer día, y cada tarjeta muestra la fecha en la que termina su plazo.
- **Alertas de riesgo:** las semanas en las que tu saldo queda en negativo y cuánto te faltaría.
- **Próximos pagos:** lo que vence en los próximos 30 días (contando hoy, hasta la misma fecha que la tarjeta de 30 días) y lo que ya venció sin pagar.

### Actualizar tu saldo

Cuando el dinero que tienes no coincida con el **Saldo actual**:

1. Pulsa **Actualizar saldo**.
2. Escribe la cantidad que tienes hoy.
3. Pulsa **Guardar**.

No sumes los ingresos que tengan fecha de hoy: la proyección ya los cuenta.

Si el saldo cambió en otra pestaña mientras lo editabas, pulsa **Cargar el saldo actual**. Comprueba si ya se descontó alguna cuota antes de volver a editarlo.

![Actualizar el saldo](docs/screenshots/03-saldo.png)

## Anotar ingresos

Entra en **Ingresos**, en el menú.

1. En **Descripción** escribe de qué se trata (por ejemplo, *Sueldo*).
2. Elige una **Categoría**, si quieres.
3. Escribe el **Monto**.
4. Elige la **fecha** en que lo vas a recibir (la primera, si se repite).
5. En **Se repite** elige *Una sola vez*, *Cada semana*, *Cada 15 días* o *Cada mes*.
6. Pulsa **Agregar ingreso**.

![Lista de ingresos](docs/screenshots/04-ingresos.png)

Para corregir un ingreso pulsa **Editar**; para borrarlo, **Eliminar**.

Si tus ingresos son irregulares, anota cada cobro que esperas como *Una sola vez*, con su fecha.

Los cobros con fecha anterior a hoy no se suman: ese dinero ya debe estar en tu saldo actual. Los de hoy sí se suman. En un ingreso que se repite, las próximas repeticiones se cuentan aunque la primera fecha ya haya pasado.

## Anotar pagos

Entra en **Pagos** y pulsa **Nuevo pago**.

1. **Descripción**: por ejemplo, *Alquiler* o *Televisor*.
2. **Categoría**: a qué grupo pertenece.
3. **Monto total**: lo que vas a pagar en total, sumando todas las cuotas.
4. **Número de cuotas**: 1 si es un solo pago; hasta 60.
5. **Primer vencimiento**: la fecha de la primera cuota. Las siguientes vencen cada mes.
6. **Prioridad**: *Esencial* o *No esencial*.
7. Pulsa **Guardar pago**.

![Nuevo pago](docs/screenshots/05-nuevo-pago.png)

Para un gasto que se repite cada mes (alquiler, una suscripción), escribe el total del período y el número de meses. Por ejemplo, un alquiler de 700 durante un año: monto total 8400 y 12 cuotas.

Si el total no se divide exacto, la última cuota lleva los centavos que sobran.

Cada cuota debe valer al menos un centavo. Para dividir un pago en 10 cuotas, por ejemplo, el total debe ser de 10 centavos o más. El simulador usa la misma regla.

### Buscar y ordenar tus pagos

![Lista de pagos](docs/screenshots/06-pagos.png)

- Para buscar, escribe parte de la descripción y pulsa **Buscar**.
- Para filtrar, elige una **Categoría** o una **Prioridad**. **Quitar filtros** vuelve a mostrar todo.
- Para ordenar, pulsa el título de una columna con flechas. Si lo pulsas otra vez, el orden se invierte. Cuando la lista no cabe a lo ancho, esos títulos aparecen como botones encima de ella.
- Se muestran 10 pagos por página; usa **Anterior** y **Siguiente**.

### Ver, cambiar y borrar un pago

Pulsa **Abrir** para ver sus cuotas.

![Un pago con sus cuotas](docs/screenshots/07-cuotas.png)

Puedes cambiar la descripción, la categoría y la prioridad, y pulsar **Guardar cambios**. El monto, la fecha y el número de cuotas no se cambian: si están mal, elimina el pago y créalo de nuevo. Si ya habías pagado alguna cuota, crea el nuevo solo con las que faltan (su total, cuántas son y el próximo vencimiento), porque lo pagado ya salió de tu saldo.

**Eliminar** borra el pago con todas sus cuotas. Si el pago cambió después de que se cargó la lista (por ejemplo, lo guardaste o pagaste una cuota en otra pestaña), no se borra: aparece un aviso y la lista se actualiza. Revísalo y, si todavía quieres borrarlo, pulsa **Eliminar** otra vez.

Si aparece **«Este pago cambió mientras lo editabas»**, alguien (o tú en otra pestaña) guardó antes o marcó una cuota como pagada. Pulsa **Cargar la versión actual**, revisa los datos y vuelve a hacer tu cambio.

![Aviso de cambio simultáneo](docs/screenshots/08-conflicto.png)

### Marcar una cuota como pagada

Cuando pagues una cuota, pulsa **Marcar como pagada** (en el Panel o dentro del pago) y confirma. La cuota sale de la proyección y **su monto se descuenta de tu saldo actual**.

Desde la aplicación no se puede deshacer. Si marcaste una cuota por error, elimina el pago, créalo de nuevo solo con las cuotas que de verdad faltan y corrige tu saldo con **Actualizar saldo**.

## La línea de tiempo

Entra en **Línea de tiempo** para ver los 90 días.

![Línea de tiempo](docs/screenshots/09-linea-de-tiempo.png)

- El gráfico muestra tu saldo día por día. Las franjas rojas son semanas en riesgo.
- Pasa el cursor sobre el gráfico (o usa las flechas del teclado) para ver cada día. En una pantalla táctil, toca el gráfico o desliza el dedo sobre él.
- La tabla incluye hoy y los días en que entra o sale dinero. Desmarca **Solo días con movimientos** para verlos todos.

Las cuotas que ya vencieron y no marcaste como pagadas se cuentan en el día de hoy.

## El simulador: probar antes de decidir

Entra en **Simulador**. Puedes probar una compra, una reducción de ingresos o las dos a la vez.

1. Para una compra: deja marcado **Comprar algo en cuotas** y escribe el monto, el número de cuotas y la fecha de la primera. Si no quieres simular una compra, desmárcalo.
2. Para ganar menos, marca **Ganar menos durante los próximos 30 días** y escribe el porcentaje. Para cada ingreso mensual se reduce solo el próximo cobro si llega entre hoy y la fecha de dentro de 30 días, inclusive. Para los demás ingresos se cuentan 30 días empezando hoy.
3. Pulsa **Simular**.

![Resultado del simulador](docs/screenshots/10-simulador.png)

Verás tu plan actual al lado del resultado. Si cambias un dato, el resultado desaparece. Pulsa **Simular** de nuevo para calcularlo con los cambios. **Nada de lo que simules se guarda.**

## Para administradores

El administrador tiene, además, dos secciones.

### Categorías

Son los grupos que todos los usuarios pueden elegir. Escribe el **Nombre**, elige si **Se usa en** pagos o ingresos y pulsa **Agregar categoría**. Puedes **Renombrar** o **Eliminar** una categoría. No se puede eliminar una que ya se está usando.

![Categorías](docs/screenshots/11-categorias.png)

### Usuarios

**Desactivar** impide que una persona entre. Si ya tenía una sesión abierta, la aplicación le pedirá que vuelva a entrar cuando intente consultar o guardar datos mientras su cuenta esté desactivada. Sus datos se conservan y puedes volver a **Activar** su cuenta. No puedes desactivar la tuya.

![Usuarios](docs/screenshots/12-usuarios.png)

## Problemas comunes

| Lo que ves | Qué significa | Qué hacer |
| --- | --- | --- |
| *Correo o contraseña incorrectos.* | Algún dato está mal escrito, o la cuenta está desactivada. | Revisa mayúsculas y vuelve a intentarlo. Si sigue igual, habla con el administrador. |
| *Tu sesión terminó. Vuelve a entrar.* | Pasaron 8 horas o la cuenta fue desactivada. | Entra de nuevo. |
| *Revisa los campos marcados.* | Falta un dato o está mal. | Mira el texto que aparece debajo de cada campo marcado. |
| *No se pudo conectar con el servidor.* | La aplicación no está en marcha o falló la red. | Comprueba tu conexión; si la instalación es tuya, vuelve a iniciarla. Tu sesión no se pierde: si ves el botón **Reintentar**, púlsalo. |
| *Este pago cambió mientras lo editabas.* | Se guardó otro cambio antes que el tuyo. | Pulsa **Cargar la versión actual** y repite tu cambio. |
| *El pago cambió antes de que lo eliminaras, así que no se borró.* | Se guardó un cambio después de que cargaste la lista. | Revisa el pago y, si todavía quieres borrarlo, pulsa **Eliminar** otra vez. |
| *No se puede completar porque otros datos dependen de este registro.* | Intentaste borrar una categoría que se está usando. | Si la usan tus pagos o ingresos, cámbialos primero. Si la usan otras personas, no se puede eliminar, pero puedes renombrarla. |
| *Ya existe un registro con esos datos.* | Ya hay una categoría con ese nombre. | Usa otro nombre. |
| *Esta cuota ya está pagada.* | La marcaste antes, quizá en otra pestaña. | Recarga la página. |
| El monto seguro es $0.00 | No te queda margen: algún día tu saldo llega a cero o queda en negativo. | Si hay **Alertas de riesgo**, míralas y usa el **Simulador** para probar cambios. |
