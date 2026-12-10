# Matriz de permisos

Sprint 5. Cada fila dice quién puede usar la pantalla o el grupo de rutas. Un rol que no figura es rechazado: la API responde 401 sin token y 403 con un rol que no corresponde. El inicio de sesión (`POST /api/auth/login`) y las sondas `GET /health` y `GET /health/base-datos` no piden usuario. Esas sondas no devuelven datos del negocio.

Roles: Administrador (A), Supervisor (S), Caja (C), Stock (K), Funcionario (F).

## Pantallas

| Pantalla | A | S | C | K | F |
|---|---|---|---|---|---|
| Inicio | sí | sí | sí | sí | sí |
| Mis lavados | | | | | sí |
| Lavados, Reservas, Ventas | sí | sí | sí | | |
| Cuentas por cobrar (consulta) | sí | sí | sí | | |
| Cuentas por cobrar (registrar pago) | sí | | sí | | |
| Caja | sí | | sí | | |
| Reporte de caja | sí | | sí | | |
| Reporte de stock | sí | sí | | sí | |
| Comisiones | sí | | | | |
| Cancelaciones | sí | | | | |
| Roles, Usuarios, Personas, Vehículos, Fosas, Productos, Servicios | sí | | | | |
| Inventario, Compras | sí | | | sí | |
| Límite de crédito (en Personas) | sí | | | | |

Supervisor consulta las cuentas y no registra pagos. Stock y Funcionario no entran a cuentas, caja, cancelaciones ni al reporte que no es el suyo.

## Grupos de endpoints

| Grupo | Lectura | Escritura sensible |
|---|---|---|
| `POST /api/auth/login` | público | |
| `POST /api/auth/register`, `GET /api/auth/me` | me: cualquier autenticado | register: A |
| Personas y productos (`GET`) | A, S, C, K | altas y cambios: A |
| Usuarios, roles, tipos | A | A |
| Vehículos y reservas | A, S, C | altas de vehículos y tipos: A |
| Lavados: listar, editar, finalizar | A, S, C | registrar lavado: A, C. Cancelar: A |
| Ventas: listar y registrar | A, S, C | anular: A. Cobrar: A, C |
| Cuentas por cobrar | A, S, C | pagos: A, C |
| Caja | A, C | abrir, mover, cerrar: A, C. Anular movimiento: A |
| Cancelaciones | A | |
| Compras e inventario | A, K | anular compra: A |
| Servicios y precios | A | A |
| Comisiones | A | A |
| `GET /api/mi-actividad` | F | |
| `GET /api/reportes/stock` | A, S, K | |
| `GET /api/reportes/caja` | A, C | |

## Casos denegados que cubren las pruebas

Sin token: ventas, lavados, caja, personas, cuentas, cancelaciones, ambos reportes, reservas, mi actividad, compras, usuarios y `GET /api/auth/me` responden 401.

Con token y rol incorrecto responden 403, entre otros: Stock en ventas, caja, reporte de caja y cancelaciones; Funcionario en ventas, reporte de stock y cuentas; Supervisor en caja y en el pago de una cuenta; Caja en el reporte de stock, en cancelaciones y al anular una venta.
