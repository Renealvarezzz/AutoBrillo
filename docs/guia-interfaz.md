# Guía mínima de interfaz

Las pantallas nuevas de AutoBrillo siguen la misma cara que Personas, Productos, Servicios y Lavados. No se agregan fuentes, botones ni estilos de tabla propios.

## Una sola fuente

El texto usa **Inter**, con Arial de respaldo, como declara `body` en `wwwroot/css/app.css`. Los botones heredan esa fuente (`font-family: inherit`). No se carga otra familia para títulos, tablas o formularios. Bootstrap Icons queda solo para los íconos.

## Un solo estilo de botón

| Uso | Clases |
|---|---|
| Acción principal del formulario | `btn btn-primary` |
| Acción secundaria (cancelar, volver) | `btn btn-outline-secondary` |
| Agregar una línea | `btn btn-outline-primary`, con el ícono `bi-plus-lg` y el texto «Agregar línea» |

No se crean clases nuevas de botón (`boton-ancho`, `secundario`, `boton-icono`).

## Acciones de tabla

Van en la columna `acciones-tabla`, en una sola línea:

```html
<div class="btn-group btn-group-sm" role="group">
  <button type="button" class="btn btn-sm btn-outline-primary" title="Editar" aria-label="Editar …">
    <i class="bi bi-pencil" aria-hidden="true"></i>
  </button>
</div>
```

- Tamaño `btn-sm` dentro de `btn-group`.
- Ícono de Bootstrap Icons y, en `title`, el nombre de la acción (tooltip).
- El mismo nombre en `aria-label`, para quien no ve el ícono.
- El botón no lleva el texto visible de la acción.

Colores ya usados: `btn-outline-primary` editar, `btn-outline-success` confirmar o terminar, `btn-outline-danger` anular o quitar.

## Lista de chequeo

Varios valores se marcan con casillas siempre visibles. No se usa `<select multiple>` ni un desplegable.

El recuadro es `lista-chequeo` (Servicios) o `lista-checks` (Personas, Productos y Lavados). Adentro, cada opción es un `form-check`: la casilla (`form-check-input`) a la izquierda y la descripción (`form-check-label`) a la derecha. En Servicios el mismo orden lo da `opcion-tipo-producto`: primero el `checkbox`, después el texto.

Lavados usa las dos clases juntas (`lista-chequeo lista-checks`) para adicionales y funcionarios.
