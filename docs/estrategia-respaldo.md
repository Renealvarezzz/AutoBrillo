# Estrategia de respaldo y recuperación

Cubre la base PostgreSQL de AutoBrillo en Supabase (R-22). No incluye secretos ni cadenas de conexión: esos valores viven en el entorno de quien administra el proyecto, no en el repositorio.

## Qué respalda cada parte

- **Supabase, plan contratado.** Los respaldos automáticos dependen del plan. En los planes que los incluyen suelen ser diarios y con una retención corta (del orden de una semana). El plan concreto de este proyecto no quedó confirmado en el Sprint: hay que leerlo en el panel de Supabase y anotar aquí la retención real.
- **Volcado del equipo.** Un `pg_dump` lógico, en formato custom, que no depende del plan. Es la copia que el equipo controla y la que se usa para el simulacro.

## Frecuencia, retención y responsable

| Qué | Frecuencia | Retención | Dónde |
|---|---|---|---|
| Respaldo automático de Supabase | la del plan contratado | la del plan | panel de Supabase, no el repositorio |
| Volcado lógico del equipo | semanal, y además antes de aplicar migraciones | los últimos 4 volcados (cerca de un mes) | almacenamiento privado fuera del repositorio |

Responsable propuesto, a confirmar con quien administra el proyecto: la persona de backend que opera Supabase. DOC-21 propone a René Alvarez. El volcado no se commitea.

## Cómo sacar el volcado

La cadena sale del entorno (`CONNECTION_STRING` o la URI de la base). No se escribe en el comando ni en un archivo del repositorio.

```bash
pg_dump --format=custom --no-owner --file "autobrillo-$(date +%Y%m%d).dump" "$CONNECTION_STRING"
```

## Cómo restaurar en una base de prueba

1. Crear una base vacía, distinta de la de producción. No restaurar encima de la base que usa la API.
2. Restaurar el volcado:

```bash
pg_restore --no-owner --dbname "$CONNECTION_STRING_PRUEBA" autobrillo-AAAAMMDD.dump
```

3. Comprobar que las tablas esperadas existen y que una fila conocida (un usuario, una venta) coincide con el origen.
4. Apuntar una API de prueba a esa base, iniciar sesión y abrir una pantalla. Si algo no cierra, se descarta la base de prueba y se conserva la de producción.

## Simulacro

El simulacro consiste en los pasos anteriores sobre una base nueva y en comparar conteos de `usuarios`, `ventas`, `cajas` y `personas` contra el origen.

En este cambio no se ejecutó el simulacro contra una base real: la consigna fue no aplicar migraciones ni tocar servidores. El procedimiento queda escrito para hacerlo en una base de prueba antes de dar por cerrada la recuperación. Hasta ese simulacro, CA-17.3 queda con el procedimiento listo y sin evidencia de una restauración corrida.
