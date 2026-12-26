# Ensayo de la defensa de Horizonte

## Recorrido de 60 minutos

| Minutos | Qué practicar |
| --- | --- |
| 0–5 | Explicar a quién le sirve Horizonte con el ejemplo del alquiler y el sueldo. |
| 5–17 | Demostrar el problema, simular una compra y abrir un pago en dos pestañas. Seguir el [manual](../MANUAL.md). |
| 17–30 | Recorrer la transacción, la consulta de la lista y el control de acceso. Mostrar las pruebas correspondientes en el [README](../README.md). |
| 30–55 | Practicar un cambio pequeño desde la prueba hasta la interfaz. |
| 55–60 | Verificar el resultado, explicar los límites y responder preguntas. |

## Demostración

1. Entra como **Usuario** con la cuenta del manual. Compara el saldo a 30 días con la primera alerta. Un mes puede cerrar en positivo y aun así faltar dinero para el alquiler antes de cobrar.
2. En **Línea de tiempo**, identifica el primer día en negativo y el cobro que permite salir de él. El monto seguro es el menor saldo de los 90 días, con un límite inferior de cero. Si el mínimo es exactamente cero, se cubren los pagos pero no queda margen.
3. En **Simulador**, prueba un total de 0,05 en 10 cuotas. Explica el error junto al monto. Cambia el total a 1000 y fija el primer vencimiento para hoy. Cada cuota es de 100. Las diferencias a 30, 60 y 90 días dependen de cuántos vencimientos entren en cada período. Vuelve al panel y comprueba que el saldo actual se conserva.
4. En **Pagos**, crea un pago de prueba de 100 en 3 cuotas con primer vencimiento el 31 de enero de 2027. Comprueba los importes 33,33, 33,33 y 33,34 y los vencimientos del 31 de enero, 28 de febrero y 31 de marzo. El cálculo parte de la fecha original para recuperar el día 31.
5. Abre ese pago en dos pestañas antes de editarlo. Guarda «Curso A» en una y luego «Curso B» en la otra. Muestra el 409 en la pestaña de red, pulsa **Cargar la versión actual** y comprueba que aparece «Curso A».
6. Sal y entra como **Administrador**. Muestra **Usuarios** y **Categorías**. Abre la prueba `Regular_user_gets_403` para explicar qué sucede si un usuario común llama directamente a esas rutas administrativas.

## Preguntas para contestar sin leer el código

### ¿Cómo demuestras que falló la segunda escritura?

La prueba llama al servicio con 0,05 en diez cuotas para atravesar la validación HTTP. El identificador asignado demuestra que se insertó el compromiso. La restricción de PostgreSQL rechaza la primera cuota de cero. Un contexto nuevo verifica que ambas tablas quedaron sin filas de esa operación.

### ¿Por qué se ejecutan tres sentencias con 1 y con 50 pagos?

La sesión exige comprobar que el usuario siga activo. La lista necesita un conteo y una página. La proyección trae la categoría y el total de cuotas pagadas en esa misma página. El interceptor cuenta las consultas reales. El desempate por identificador hace estable el orden de filas con el mismo valor.

### ¿Qué distingue los errores 401, 403, 404 y 409?

401 indica que se necesita una sesión válida. Un usuario común que intenta administrar categorías recibe 403. Un pago de otro usuario queda fuera de la consulta y devuelve 404. Una edición basada en una versión antigua devuelve 409.

### ¿Por qué una transacción al leer si el pago ya es atómico?

Con saldo de 1000, alquiler de 1500, sueldo de 2000 y otra cuota de 300, quedan 1200. Si el pago se confirma entre la lectura del saldo y la de las cuotas, se podrían combinar los 1000 originales con una lista que ya excluye el alquiler. Eso daría 2700. Con `RepeatableRead` las tres consultas ven el mismo instante. El cálculo se ejecuta después de cerrar la transacción.

### ¿Qué pasa si se paga dos veces una cuota?

La API rechaza una cuota que ya figura pagada. Si las dos peticiones la leyeron pendiente, EF Core comprueba su estado y el saldo al guardar. Si cambió alguno, se revierte la escritura y se informa el conflicto.

## Ejercicio de 25 minutos

Practica en una rama de trabajo. El ejercicio consiste en añadir un filtro opcional **Solo pagos con cuotas pendientes**. Es una propuesta de práctica, no una función incluida en el MVP.

1. **0–5 min.** En `PaymentCommitmentListTests.cs` prepara un pago completo y otro con una cuota pendiente. Con el filtro activo deben quedar un elemento y un total de uno. Sin filtro deben volver los dos.
2. **5–12 min.** En `PaymentCommitmentQuery` agrega un parámetro booleano opcional. En `PaymentCommitmentsController.List` aplica `Any` sobre las cuotas pendientes antes de `CountAsync`. Conserva el filtro por propietario, el orden y la paginación.
3. **12–19 min.** En `PaymentsPage.tsx` agrega la casilla a los filtros. Al cambiarla, vuelve a la página 1. Comprueba que **Quitar filtros** también la desmarca.
4. **19–25 min.** Ejecuta las pruebas de la lista, revisa el conteo de SQL y combina la casilla con la búsqueda y la prioridad. Explica por qué filtrar solo las diez filas visibles produciría páginas incompletas y un total incorrecto.

Desde `backend/` puedes ejecutar solo las pruebas de la lista con Docker en marcha.

```bash
dotnet test --project tests/Horizonte.IntegrationTests --filter-class Horizonte.IntegrationTests.PaymentCommitmentListTests
```
