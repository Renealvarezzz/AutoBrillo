# Informe de calidad — Sprint 5

## Compilación y pruebas (CA-17.4)

`dotnet build` y `dotnet test` pasan en local antes de cada push a `main`. El flujo de GitHub Actions es `.github/workflows/build-test.yml`: en cada push a `main` compila y prueba con .NET 10.

No queda un defecto crítico nuevo de este Sprint. Sigue vigente la regla ya construida de anular una venta cobrada: si el cobro está en una caja cerrada, la anulación se rechaza (D-07). No se cambió, porque el refinamiento la dejó pendiente de una decisión del negocio.

## Tiempo de las listas (CA-17.5)

El acuerdo propuesto en el plan es 3 segundos. La prueba del reporte de stock, sobre la base de prueba en memoria, mide la consulta y exige que tarde menos de 3 segundos. Cumple.

Eso no reemplaza una medición con los datos reales. Después de aplicar las migraciones y redesplegar la API, conviene cronometrar en el navegador Cuentas por cobrar, Cancelaciones, Reporte de stock y Reporte de caja, y anotar los tiempos en este informe.

## Pérdida de conexión (CA-17.6)

Si el navegador no llega al servidor, la aplicación muestra: «No hay conexión con el servidor. Los datos ya guardados siguen en el sistema. Volvé a intentar cuando vuelva la conexión.»

La sesión guardada no se borra por ese corte. Un alta o un pago que no llegó al servidor no se da por hecho: el mensaje queda y los campos no se limpian. Una prueba automática corta la red del cliente HTTP y comprueba el texto.

## Respaldo (CA-17.3)

La estrategia está en `docs/estrategia-respaldo.md`. El simulacro de restauración no se corrió contra una base: este cambio no aplica migraciones ni toca servidores. Hace falta ejecutarlo en una base de prueba y guardar el resultado.

## Permisos (CA-17.1, CA-17.2)

La matriz está en `docs/matriz-permisos.md`. Toda acción de controlador declara autenticación o es el login. Las pruebas pegan a las rutas sin token (401) y con roles que no corresponden (403).

## Fosas (CA-11.8 a CA-11.10)

Entró el arrastre: diez fosas, el administrador las nombra y las activa, y lavados y reservas apuntan a la fosa del mismo número. Una fosa desactivada no se ofrece. Ningún servicio quedó atado a una fosa.

## Interfaz (CA-17.7)

La lista de verificación está en `docs/revision-interfaz-sprint5.md`.
