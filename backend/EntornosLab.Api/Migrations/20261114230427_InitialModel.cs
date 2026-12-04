using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EntornosLab.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "academico");

            migrationBuilder.EnsureSchema(
                name: "seguimiento");

            migrationBuilder.EnsureSchema(
                name: "orquestacion");

            migrationBuilder.EnsureSchema(
                name: "seguridad");

            migrationBuilder.CreateTable(
                name: "asignaturas",
                schema: "academico",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nombre = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asignaturas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "usuarios",
                schema: "seguridad",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_sso = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    correo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    nombre = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    rol = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                    table.CheckConstraint("ck_usuario_rol", "rol IN ('Estudiante','Docente','Administrador')");
                });

            migrationBuilder.CreateTable(
                name: "ofertas",
                schema: "academico",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    asignatura_id = table.Column<Guid>(type: "uuid", nullable: false),
                    docente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    paralelo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    cupo = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ofertas", x => x.id);
                    table.CheckConstraint("ck_oferta_cupo", "cupo > 0");
                    table.CheckConstraint("ck_oferta_estado", "estado IN ('Borrador','Abierta','Cerrada')");
                    table.ForeignKey(
                        name: "FK_ofertas_asignaturas_asignatura_id",
                        column: x => x.asignatura_id,
                        principalSchema: "academico",
                        principalTable: "asignaturas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ofertas_usuarios_docente_id",
                        column: x => x.docente_id,
                        principalSchema: "seguridad",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "matriculas",
                schema: "academico",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_matriculas", x => x.id);
                    table.UniqueConstraint("AK_matriculas_id_oferta_id", x => new { x.id, x.oferta_id });
                    table.ForeignKey(
                        name: "FK_matriculas_ofertas_oferta_id",
                        column: x => x.oferta_id,
                        principalSchema: "academico",
                        principalTable: "ofertas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_matriculas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "seguridad",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plantillas",
                schema: "orquestacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    nivel = table.Column<int>(type: "integer", nullable: false),
                    herramientas = table.Column<string[]>(type: "text[]", nullable: false),
                    fase = table.Column<string>(type: "text", nullable: false),
                    nombre_cr = table.Column<string>(type: "text", nullable: true),
                    namespace_cr = table.Column<string>(type: "text", nullable: true),
                    uid_cr = table.Column<string>(type: "text", nullable: true),
                    imagen_tag = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plantillas", x => x.id);
                    table.UniqueConstraint("AK_plantillas_id_oferta_id", x => new { x.id, x.oferta_id });
                    table.CheckConstraint("ck_plantilla_fase", "fase IN ('Pending','Building','Ready','Failed')");
                    table.CheckConstraint("ck_plantilla_nivel", "nivel BETWEEN 1 AND 3");
                    table.CheckConstraint("ck_plantilla_revision", "revision > 0");
                    table.ForeignKey(
                        name: "FK_plantillas_ofertas_oferta_id",
                        column: x => x.oferta_id,
                        principalSchema: "academico",
                        principalTable: "ofertas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "laboratorios",
                schema: "orquestacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    matricula_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plantilla_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tiempo_inactividad_minutos = table.Column<int>(type: "integer", nullable: false),
                    fase = table.Column<string>(type: "text", nullable: false),
                    nombre_cr = table.Column<string>(type: "text", nullable: true),
                    namespace_cr = table.Column<string>(type: "text", nullable: true),
                    uid_cr = table.Column<string>(type: "text", nullable: true),
                    url_acceso = table.Column<string>(type: "text", nullable: true),
                    ultima_actividad = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    observado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    finalizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_laboratorios", x => x.id);
                    table.CheckConstraint("ck_lab_fase", "fase IN ('Pending','Provisioning','Running','Hibernating','Terminating','Failed')");
                    table.CheckConstraint("ck_lab_inactividad", "tiempo_inactividad_minutos >= 5");
                    table.ForeignKey(
                        name: "FK_laboratorios_matriculas_matricula_id_oferta_id",
                        columns: x => new { x.matricula_id, x.oferta_id },
                        principalSchema: "academico",
                        principalTable: "matriculas",
                        principalColumns: new[] { "id", "oferta_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_laboratorios_plantillas_plantilla_id_oferta_id",
                        columns: x => new { x.plantilla_id, x.oferta_id },
                        principalSchema: "orquestacion",
                        principalTable: "plantillas",
                        principalColumns: new[] { "id", "oferta_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "solicitudes",
                schema: "orquestacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plantilla_id = table.Column<Guid>(type: "uuid", nullable: true),
                    laboratorio_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tipo = table.Column<string>(type: "text", nullable: false),
                    ambito = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    clave_repeticion = table.Column<Guid>(type: "uuid", nullable: false),
                    hash_contenido = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    creada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reclamo_hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes", x => x.id);
                    table.CheckConstraint("ck_hash", "hash_contenido ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_solicitud_estado", "estado IN ('EnCola','Ejecutando','Completada','Fallida','RequiereRevision')");
                    table.CheckConstraint("ck_solicitud_objetivo", "(tipo = 'PublicarPlantilla' AND plantilla_id IS NOT NULL AND laboratorio_id IS NULL) OR (tipo = 'SolicitarLaboratorio' AND laboratorio_id IS NOT NULL AND plantilla_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_solicitudes_laboratorios_laboratorio_id",
                        column: x => x.laboratorio_id,
                        principalSchema: "orquestacion",
                        principalTable: "laboratorios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_solicitudes_plantillas_plantilla_id",
                        column: x => x.plantilla_id,
                        principalSchema: "orquestacion",
                        principalTable: "plantillas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_solicitudes_usuarios_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "seguridad",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "eventos",
                schema: "seguimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitud_id = table.Column<Guid>(type: "uuid", nullable: false),
                    laboratorio_id = table.Column<Guid>(type: "uuid", nullable: true),
                    alias = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fase = table.Column<string>(type: "text", nullable: true),
                    mensaje_sanitizado = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ocurrido_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_eventos", x => x.id);
                    table.ForeignKey(
                        name: "FK_eventos_laboratorios_laboratorio_id",
                        column: x => x.laboratorio_id,
                        principalSchema: "orquestacion",
                        principalTable: "laboratorios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_eventos_solicitudes_solicitud_id",
                        column: x => x.solicitud_id,
                        principalSchema: "orquestacion",
                        principalTable: "solicitudes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_asignaturas_codigo",
                schema: "academico",
                table: "asignaturas",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_eventos_laboratorio_id",
                schema: "seguimiento",
                table: "eventos",
                column: "laboratorio_id");

            migrationBuilder.CreateIndex(
                name: "IX_eventos_solicitud_id_ocurrido_en",
                schema: "seguimiento",
                table: "eventos",
                columns: new[] { "solicitud_id", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "IX_laboratorios_matricula_id",
                schema: "orquestacion",
                table: "laboratorios",
                column: "matricula_id",
                unique: true,
                filter: "finalizado_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_laboratorios_matricula_id_oferta_id",
                schema: "orquestacion",
                table: "laboratorios",
                columns: new[] { "matricula_id", "oferta_id" });

            migrationBuilder.CreateIndex(
                name: "IX_laboratorios_plantilla_id_oferta_id",
                schema: "orquestacion",
                table: "laboratorios",
                columns: new[] { "plantilla_id", "oferta_id" });

            migrationBuilder.CreateIndex(
                name: "IX_matriculas_oferta_id",
                schema: "academico",
                table: "matriculas",
                column: "oferta_id");

            migrationBuilder.CreateIndex(
                name: "IX_matriculas_usuario_id_oferta_id",
                schema: "academico",
                table: "matriculas",
                columns: new[] { "usuario_id", "oferta_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ofertas_asignatura_id_paralelo_periodo",
                schema: "academico",
                table: "ofertas",
                columns: new[] { "asignatura_id", "paralelo", "periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ofertas_docente_id",
                schema: "academico",
                table: "ofertas",
                column: "docente_id");

            migrationBuilder.CreateIndex(
                name: "IX_plantillas_oferta_id_revision",
                schema: "orquestacion",
                table: "plantillas",
                columns: new[] { "oferta_id", "revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_actor_id_ambito_clave_repeticion",
                schema: "orquestacion",
                table: "solicitudes",
                columns: new[] { "actor_id", "ambito", "clave_repeticion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_estado_creada_en",
                schema: "orquestacion",
                table: "solicitudes",
                columns: new[] { "estado", "creada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_laboratorio_id",
                schema: "orquestacion",
                table: "solicitudes",
                column: "laboratorio_id");

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_plantilla_id",
                schema: "orquestacion",
                table: "solicitudes",
                column: "plantilla_id");

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_correo",
                schema: "seguridad",
                table: "usuarios",
                column: "correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_subject_sso",
                schema: "seguridad",
                table: "usuarios",
                column: "subject_sso",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "eventos",
                schema: "seguimiento");

            migrationBuilder.DropTable(
                name: "solicitudes",
                schema: "orquestacion");

            migrationBuilder.DropTable(
                name: "laboratorios",
                schema: "orquestacion");

            migrationBuilder.DropTable(
                name: "matriculas",
                schema: "academico");

            migrationBuilder.DropTable(
                name: "plantillas",
                schema: "orquestacion");

            migrationBuilder.DropTable(
                name: "ofertas",
                schema: "academico");

            migrationBuilder.DropTable(
                name: "asignaturas",
                schema: "academico");

            migrationBuilder.DropTable(
                name: "usuarios",
                schema: "seguridad");
        }
    }
}
