-- Límite de crédito del cliente y cliente de la venta (PBI-012).
-- Vacío o cero significa sin crédito. Las ventas anteriores quedan sin cliente
-- y no generan deuda. personas y ventas ya tienen RLS.
-- Idempotente.

alter table public.personas
  add column if not exists "LimiteCredito" numeric(18,0) null;

do $$
begin
  if not exists (
    select 1 from pg_constraint where conname = 'personas_limite_credito_no_negativo'
  ) then
    alter table public.personas
      add constraint personas_limite_credito_no_negativo
      check ("LimiteCredito" is null or "LimiteCredito" >= 0);
  end if;
end $$;

alter table public.ventas
  add column if not exists "Id_Personas" integer null references public.personas("Id_Personas");

create index if not exists ix_ventas_persona on public.ventas ("Id_Personas");
