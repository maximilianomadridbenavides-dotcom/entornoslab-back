-- Ejecutar con el propietario de los esquemas de EntornosLab en Supabase.
-- El rol empieza sin LOGIN. Establecer la contraseña fuera del editor SQL.
BEGIN;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'entornoslab_api') THEN
    CREATE ROLE entornoslab_api NOLOGIN;
  END IF;
END $$;

GRANT CONNECT ON DATABASE postgres TO entornoslab_api;
GRANT USAGE ON SCHEMA seguridad, academico, orquestacion TO entornoslab_api;
GRANT SELECT ON seguridad.usuarios,
  academico.asignaturas, academico.ofertas, academico.matriculas,
  orquestacion.plantillas, orquestacion.laboratorios, orquestacion.solicitudes
TO entornoslab_api;

DO $$
DECLARE
  target regclass;
BEGIN
  FOREACH target IN ARRAY ARRAY[
    'seguridad.usuarios'::regclass,
    'academico.asignaturas'::regclass,
    'academico.ofertas'::regclass,
    'academico.matriculas'::regclass,
    'orquestacion.plantillas'::regclass,
    'orquestacion.laboratorios'::regclass,
    'orquestacion.solicitudes'::regclass
  ] LOOP
    EXECUTE format('ALTER TABLE %s ENABLE ROW LEVEL SECURITY', target);
    EXECUTE format('DROP POLICY IF EXISTS entornoslab_api_lectura ON %s', target);
    EXECUTE format(
      'CREATE POLICY entornoslab_api_lectura ON %s FOR SELECT TO entornoslab_api USING (true)',
      target
    );
  END LOOP;
END $$;

COMMIT;
