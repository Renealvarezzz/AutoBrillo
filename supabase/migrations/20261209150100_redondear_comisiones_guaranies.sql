-- Comisiones en guaraníes enteros.
-- Por cada venta, y por separado si están anuladas, redondea la suma
-- y reparte el resto de a un guaraní empezando por el id menor.
-- Si ya son enteras, el grupo no entra y no se modifica ninguna fila.
-- Idempotente.

with grupos as (
  select
    "Id_Ventas",
    "Anulada",
    round(sum("Importe"), 0) as total,
    count(*)::numeric as n
  from public.comisiones
  group by "Id_Ventas", "Anulada"
  having bool_or("Importe" <> trunc("Importe"))
),
orden as (
  select
    c."Id_Comisiones",
    trunc(g.total / g.n) as base,
    (g.total - trunc(g.total / g.n) * g.n) as resto,
    (row_number() over (partition by c."Id_Ventas", c."Anulada" order by c."Id_Comisiones") - 1) as idx
  from public.comisiones c
  join grupos g on g."Id_Ventas" = c."Id_Ventas" and g."Anulada" = c."Anulada"
)
update public.comisiones c
set "Importe" = o.base + case when o.idx < o.resto then 1 else 0 end
from orden o
where c."Id_Comisiones" = o."Id_Comisiones"
  and c."Importe" <> (o.base + case when o.idx < o.resto then 1 else 0 end);
