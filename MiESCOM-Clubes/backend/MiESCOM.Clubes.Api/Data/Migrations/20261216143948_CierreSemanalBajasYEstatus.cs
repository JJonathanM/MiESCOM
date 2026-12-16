using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace MiESCOM.Clubes.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CierreSemanalBajasYEstatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion");

            migrationBuilder.AlterColumn<int>(
                name: "registrada_por_id",
                table: "sesion",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<bool>(
                name: "suspendida",
                table: "sesion",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "clave_vigente",
                table: "inscripcion",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true,
                computedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'BAJA_POR_FALTAS') THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END",
                oldClrType: typeof(string),
                oldType: "varchar(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");

            migrationBuilder.CreateTable(
                name: "alumno",
                columns: table => new
                {
                    boleta = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    estatus = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ultimo_periodo = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: true),
                    consultado_en = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alumno", x => x.boleta);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "dia_sin_clases",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    desde = table.Column<DateTime>(type: "date", nullable: false),
                    hasta = table.Column<DateTime>(type: "date", nullable: false),
                    motivo = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dia_sin_clases", x => x.id);
                    table.CheckConstraint("ck_dia_sin_clases_fechas", "desde <= hasta");
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion",
                sql: "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL) AND (estado NOT IN ('NO_SE_PRESENTO', 'BAJA_POR_FALTAS') OR cerrada_en IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion",
                sql: "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA', 'NO_SE_PRESENTO', 'BAJA_POR_FALTAS')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Escrito a mano: lo que la versión anterior no admite. Las listas que cerró el sistema se
            // quitan y las bajas por faltas quedan como cerradas.
            migrationBuilder.Sql("DELETE FROM sesion WHERE registrada_por_id IS NULL OR suspendida;");
            migrationBuilder.Sql("UPDATE inscripcion SET estado = 'NO_SE_PRESENTO' WHERE estado = 'BAJA_POR_FALTAS';");

            migrationBuilder.DropTable(
                name: "alumno");

            migrationBuilder.DropTable(
                name: "dia_sin_clases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion");

            migrationBuilder.DropColumn(
                name: "suspendida",
                table: "sesion");

            migrationBuilder.AlterColumn<int>(
                name: "registrada_por_id",
                table: "sesion",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "clave_vigente",
                table: "inscripcion",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true,
                computedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END",
                oldClrType: typeof(string),
                oldType: "varchar(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'BAJA_POR_FALTAS') THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion",
                sql: "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL) AND (estado <> 'NO_SE_PRESENTO' OR cerrada_en IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion",
                sql: "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA', 'NO_SE_PRESENTO')");
        }
    }
}
