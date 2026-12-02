-- El rol de acceso pasa de «Funcionarios» a «Funcionario», en singular,
-- igual que el tipo de persona. Quien ya tenía el rol lo conserva.
-- Idempotente: si la descripción ya es Funcionario, el update no cambia filas.
update public.roles
set "Descripcion" = 'Funcionario'
where "Descripcion" = 'Funcionarios';
