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

-- El rol puede terminar el primer acceso únicamente en las dos columnas de estado.
DO $$
BEGIN
  IF EXISTS (
    SELECT 1 FROM information_schema.columns
    WHERE table_schema = 'seguridad' AND table_name = 'usuarios'
      AND column_name = 'requiere_cambio_contrasena'
  ) THEN
    GRANT UPDATE (requiere_cambio_contrasena, contrasena_cambiada_en)
      ON seguridad.usuarios TO entornoslab_api;
    IF NOT EXISTS (
      SELECT 1 FROM pg_policies
      WHERE schemaname = 'seguridad' AND tablename = 'usuarios'
        AND policyname = 'entornoslab_api_cambio_inicial'
    ) THEN
      CREATE POLICY entornoslab_api_cambio_inicial ON seguridad.usuarios
        FOR UPDATE TO entornoslab_api
        USING (activo AND requiere_cambio_contrasena)
        WITH CHECK (activo AND NOT requiere_cambio_contrasena AND contrasena_cambiada_en IS NOT NULL);
    END IF;
  END IF;
END $$;

COMMIT;
