using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiESCOM.Clubes.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ValidacionesDeIntegridad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "bloqueado_hasta",
                table: "usuario_gestion",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intentos_fallidos",
                table: "usuario_gestion",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "nombre_alumno",
                table: "inscripcion",
                type: "varchar(302)",
                maxLength: 302,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(250)",
                oldMaxLength: 250);

            migrationBuilder.AddColumn<string>(
                name: "clave_vigente",
                table: "inscripcion",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true,
                computedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion",
                sql: "rol IN ('PRESIDENTE', 'ADMIN')");

            migrationBuilder.CreateIndex(
                name: "ix_inscripcion_clave_vigente",
                table: "inscripcion",
                column: "clave_vigente",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion",
                sql: "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion",
                sql: "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_actividad_categoria",
                table: "actividad",
                sql: "categoria IN ('deportiva', 'cultural')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_actividad_tipo",
                table: "actividad",
                sql: "tipo IN ('CLUB', 'TALLER')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion");

            migrationBuilder.DropIndex(
                name: "ix_inscripcion_clave_vigente",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_actividad_categoria",
                table: "actividad");

            migrationBuilder.DropCheckConstraint(
                name: "ck_actividad_tipo",
                table: "actividad");

            migrationBuilder.DropColumn(
                name: "clave_vigente",
                table: "inscripcion");

            migrationBuilder.DropColumn(
                name: "bloqueado_hasta",
                table: "usuario_gestion");

            migrationBuilder.DropColumn(
                name: "intentos_fallidos",
                table: "usuario_gestion");

            migrationBuilder.AlterColumn<string>(
                name: "nombre_alumno",
                table: "inscripcion",
                type: "varchar(250)",
                maxLength: 250,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(302)",
                oldMaxLength: 302);
        }
    }
}
