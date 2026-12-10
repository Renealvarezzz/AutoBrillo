-- Anulación de un movimiento manual de caja (PBI-014).
-- No se borra: queda Anulado, con usuario, fecha y motivo, y no suma al saldo.
-- La tabla ya tiene RLS. Idempotente.

alter table public.cajas_movimientos
  add column if not exists "Estado" varchar(20) not null default 'Vigente';

alter table public.cajas_movimientos
  add column if not exists "FechaAnulacion" timestamp null;

alter table public.cajas_movimientos
  add column if not exists "Id_Usuarios_Anulacion" integer null references public.usuarios("Id_Usuarios");

alter table public.cajas_movimientos
  add column if not exists "MotivoAnulacion" varchar(250) null;

do $$
begin
  if not exists (
    select 1 from pg_constraint where conname = 'cajas_movimientos_anulacion_coherente'
  ) then
    alter table public.cajas_movimientos
      add constraint cajas_movimientos_anulacion_coherente check (
        ("Estado" = 'Vigente' and "FechaAnulacion" is null and "Id_Usuarios_Anulacion" is null and "MotivoAnulacion" is null)
        or ("Estado" = 'Anulado' and "FechaAnulacion" is not null and "Id_Usuarios_Anulacion" is not null and "MotivoAnulacion" is not null)
      );
  end if;
end $$;
