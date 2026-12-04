using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace EntornosLab.Api.Migrations;
[DbContext(typeof(EntornosDbContext))]
[Migration("20261114230428_BusinessRules")]
public class BusinessRules:Migration {
 protected override void Up(MigrationBuilder migrationBuilder) {migrationBuilder.Sql("""
CREATE FUNCTION academico.validar_matricula() RETURNS trigger LANGUAGE plpgsql AS $fn$
DECLARE limite integer;
BEGIN
 IF TG_OP = 'UPDATE' AND (NEW.usuario_id <> OLD.usuario_id OR NEW.oferta_id <> OLD.oferta_id) THEN
  RAISE EXCEPTION 'La identidad de la matrícula es inmutable' USING ERRCODE='23514';
 END IF;
 SELECT cupo INTO limite FROM academico.ofertas WHERE id=NEW.oferta_id FOR UPDATE;
 IF NEW.activa AND (TG_OP='INSERT' OR NOT OLD.activa) THEN
  IF NOT EXISTS(SELECT 1 FROM seguridad.usuarios WHERE id=NEW.usuario_id AND activo AND rol='Estudiante') THEN
   RAISE EXCEPTION 'Estudiante no habilitado' USING ERRCODE='23514';
  END IF;
  IF (SELECT count(*) FROM academico.matriculas WHERE oferta_id=NEW.oferta_id AND activa AND id<>NEW.id)>=limite THEN
   RAISE EXCEPTION 'Cupo de matrícula agotado' USING ERRCODE='23514';
  END IF;
 END IF;
 IF NOT NEW.activa AND EXISTS(SELECT 1 FROM orquestacion.laboratorios WHERE matricula_id=NEW.id AND finalizado_en IS NULL) THEN
  RAISE EXCEPTION 'Matrícula con reserva de laboratorio' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END $fn$;
CREATE TRIGGER tr_matricula BEFORE INSERT OR UPDATE ON academico.matriculas FOR EACH ROW EXECUTE FUNCTION academico.validar_matricula();

CREATE FUNCTION academico.validar_oferta() RETURNS trigger LANGUAGE plpgsql AS $fn$
BEGIN
 IF NOT EXISTS(SELECT 1 FROM seguridad.usuarios WHERE id=NEW.docente_id AND activo AND rol IN ('Docente','Administrador')) THEN
  RAISE EXCEPTION 'Docente no habilitado' USING ERRCODE='23514';
 END IF;
 IF NEW.cupo < (SELECT count(*) FROM academico.matriculas WHERE oferta_id=NEW.id AND activa)
 OR NEW.cupo < (SELECT count(*) FROM orquestacion.laboratorios WHERE oferta_id=NEW.id AND finalizado_en IS NULL) THEN
  RAISE EXCEPTION 'Cupo inferior a ocupación vigente' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END $fn$;
CREATE TRIGGER tr_oferta BEFORE INSERT OR UPDATE ON academico.ofertas FOR EACH ROW EXECUTE FUNCTION academico.validar_oferta();

CREATE FUNCTION orquestacion.validar_laboratorio() RETURNS trigger LANGUAGE plpgsql AS $fn$
DECLARE limite integer;
BEGIN
 IF TG_OP='UPDATE' THEN
  IF NEW.matricula_id<>OLD.matricula_id OR NEW.plantilla_id<>OLD.plantilla_id OR NEW.oferta_id<>OLD.oferta_id THEN
   RAISE EXCEPTION 'Identidad del laboratorio inmutable' USING ERRCODE='23514';
  END IF;
  IF OLD.finalizado_en IS NOT NULL AND NEW.finalizado_en IS NULL THEN
   RAISE EXCEPTION 'Una reserva finalizada no se reactiva' USING ERRCODE='23514';
  END IF;
  RETURN NEW;
 END IF;
 SELECT cupo INTO limite FROM academico.ofertas WHERE id=NEW.oferta_id AND estado='Abierta' FOR UPDATE;
 IF limite IS NULL THEN RAISE EXCEPTION 'Oferta no abierta' USING ERRCODE='23514'; END IF;
 IF NEW.finalizado_en IS NOT NULL OR NEW.fase<>'Pending' THEN
  RAISE EXCEPTION 'Admisión inicial inválida' USING ERRCODE='23514';
 END IF;
 IF NOT EXISTS(SELECT 1 FROM academico.matriculas m JOIN seguridad.usuarios u ON u.id=m.usuario_id WHERE m.id=NEW.matricula_id AND m.oferta_id=NEW.oferta_id AND m.activa AND u.activo) THEN
  RAISE EXCEPTION 'Matrícula no habilitada' USING ERRCODE='23514';
 END IF;
 IF NOT EXISTS(SELECT 1 FROM orquestacion.plantillas WHERE id=NEW.plantilla_id AND oferta_id=NEW.oferta_id AND fase='Ready') THEN
  RAISE EXCEPTION 'Plantilla no disponible' USING ERRCODE='23514';
 END IF;
 IF (SELECT count(*) FROM orquestacion.laboratorios WHERE oferta_id=NEW.oferta_id AND finalizado_en IS NULL)>=limite THEN
  RAISE EXCEPTION 'Cupo de laboratorio agotado' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END $fn$;
CREATE TRIGGER tr_laboratorio BEFORE INSERT OR UPDATE ON orquestacion.laboratorios FOR EACH ROW EXECUTE FUNCTION orquestacion.validar_laboratorio();

CREATE FUNCTION orquestacion.proteger_plantilla() RETURNS trigger LANGUAGE plpgsql AS $fn$
BEGIN
 IF NEW.oferta_id<>OLD.oferta_id OR NEW.revision<>OLD.revision OR NEW.nivel<>OLD.nivel OR NEW.herramientas IS DISTINCT FROM OLD.herramientas THEN
  RAISE EXCEPTION 'Crear una nueva revisión de plantilla' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END $fn$;
CREATE TRIGGER tr_plantilla BEFORE UPDATE ON orquestacion.plantillas FOR EACH ROW EXECUTE FUNCTION orquestacion.proteger_plantilla();

CREATE FUNCTION orquestacion.validar_solicitud() RETURNS trigger LANGUAGE plpgsql AS $fn$
BEGIN
 IF NEW.tipo='SolicitarLaboratorio' AND NOT EXISTS(SELECT 1 FROM orquestacion.laboratorios l JOIN academico.matriculas m ON m.id=l.matricula_id WHERE l.id=NEW.laboratorio_id AND m.usuario_id=NEW.actor_id) THEN
  RAISE EXCEPTION 'Actor ajeno al laboratorio' USING ERRCODE='23514';
 END IF;
 IF NEW.tipo='PublicarPlantilla' AND NOT EXISTS(SELECT 1 FROM orquestacion.plantillas p JOIN academico.ofertas o ON o.id=p.oferta_id JOIN seguridad.usuarios u ON u.id=NEW.actor_id WHERE p.id=NEW.plantilla_id AND (o.docente_id=NEW.actor_id OR u.rol='Administrador')) THEN
  RAISE EXCEPTION 'Actor no responsable de oferta' USING ERRCODE='23514';
 END IF;
 IF TG_OP='UPDATE' AND (NEW.actor_id<>OLD.actor_id OR NEW.tipo<>OLD.tipo OR NEW.ambito<>OLD.ambito OR NEW.clave_repeticion<>OLD.clave_repeticion OR NEW.hash_contenido<>OLD.hash_contenido OR NEW.plantilla_id IS DISTINCT FROM OLD.plantilla_id OR NEW.laboratorio_id IS DISTINCT FROM OLD.laboratorio_id) THEN
  RAISE EXCEPTION 'Intención inmutable' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END $fn$;
CREATE TRIGGER tr_solicitud BEFORE INSERT OR UPDATE ON orquestacion.solicitudes FOR EACH ROW EXECUTE FUNCTION orquestacion.validar_solicitud();

CREATE FUNCTION seguimiento.proteger_evento() RETURNS trigger LANGUAGE plpgsql AS $fn$
BEGIN RAISE EXCEPTION 'Evento de seguimiento inmutable' USING ERRCODE='23514'; END $fn$;
CREATE TRIGGER tr_evento BEFORE UPDATE OR DELETE ON seguimiento.eventos FOR EACH ROW EXECUTE FUNCTION seguimiento.proteger_evento();

""");}
 protected override void Down(MigrationBuilder migrationBuilder) {migrationBuilder.Sql("""
DROP TRIGGER IF EXISTS tr_matricula ON academico.matriculas; DROP FUNCTION IF EXISTS academico.validar_matricula();
DROP TRIGGER IF EXISTS tr_oferta ON academico.ofertas; DROP FUNCTION IF EXISTS academico.validar_oferta();
DROP TRIGGER IF EXISTS tr_laboratorio ON orquestacion.laboratorios; DROP FUNCTION IF EXISTS orquestacion.validar_laboratorio();
DROP TRIGGER IF EXISTS tr_plantilla ON orquestacion.plantillas; DROP FUNCTION IF EXISTS orquestacion.proteger_plantilla();
DROP TRIGGER IF EXISTS tr_solicitud ON orquestacion.solicitudes; DROP FUNCTION IF EXISTS orquestacion.validar_solicitud();
DROP TRIGGER IF EXISTS tr_evento ON seguimiento.eventos; DROP FUNCTION IF EXISTS seguimiento.proteger_evento();
""");}
}
