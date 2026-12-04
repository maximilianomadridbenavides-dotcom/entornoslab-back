using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EntornosLab.Api.Migrations
{
    /// <inheritdoc />
    public partial class Semana06PrimerAcceso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "contrasena_cambiada_en",
                schema: "seguridad",
                table: "usuarios",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "requiere_cambio_contrasena",
                schema: "seguridad",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'entornoslab_api') THEN
                        GRANT UPDATE (requiere_cambio_contrasena, contrasena_cambiada_en)
                            ON seguridad.usuarios TO entornoslab_api;
                        CREATE POLICY entornoslab_api_cambio_inicial ON seguridad.usuarios
                            FOR UPDATE TO entornoslab_api
                            USING (activo AND requiere_cambio_contrasena)
                            WITH CHECK (activo AND NOT requiere_cambio_contrasena AND contrasena_cambiada_en IS NOT NULL);
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP POLICY IF EXISTS entornoslab_api_cambio_inicial ON seguridad.usuarios;");
            migrationBuilder.DropColumn(
                name: "contrasena_cambiada_en",
                schema: "seguridad",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "requiere_cambio_contrasena",
                schema: "seguridad",
                table: "usuarios");
        }
    }
}
