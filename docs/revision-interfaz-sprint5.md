# Revisión de interfaz — Sprint 5

Contraste con `docs/guia-interfaz.md`. Las pantallas nuevas reutilizan el panel, la grilla, `TablaDatos` y los botones ya usados. No se agregó una fuente ni una clase nueva de botón.

| Criterio de la guía | Cuentas por cobrar | Cancelaciones | Reporte de stock | Reporte de caja | Límite en Personas | Anular en Caja |
|---|---|---|---|---|---|---|
| Texto con la fuente de la aplicación | sí | sí | sí | sí | sí | sí |
| Acción principal `btn btn-primary` | Consultar y Registrar pago | Consultar | Consultar | Consultar | el guardado que ya existía | |
| Acción secundaria `btn btn-outline-secondary` | Cancelar el pago | | | | Cancelar, ya existente | |
| Acción de tabla compacta, ícono, `title` y `aria-label` | Registrar pago | no hay acción por fila | no hay acción por fila | no hay acción por fila | editar y eliminar, ya existentes | Anular movimiento |
| Sin `<select multiple>` | sí | sí | sí | sí | sí | sí |
| Sin botón de exportar | sí | sí | sí | sí | sí | sí |

El pago de una cuenta y la anulación de un movimiento usan `btn-group btn-group-sm` con ícono, sin el texto de la acción dentro del botón.

Las pantallas que ya estaban (Lavados, Ventas, Caja, Personas, Reservas) no se reescribieron. Ventas suma el cliente y el crédito disponible con los mismos campos y botones. Personas suma el límite como un input numérico, debajo de las casillas de tipo.

Esta revisión es de marcado y de las pruebas que leen ese marcado. Un recorrido en el navegador con la API desplegada queda como paso manual, después de aplicar las migraciones.
