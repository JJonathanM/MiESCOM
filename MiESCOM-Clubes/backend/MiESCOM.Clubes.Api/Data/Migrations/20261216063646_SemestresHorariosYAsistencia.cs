using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace MiESCOM.Clubes.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SemestresHorariosYAsistencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion");

            migrationBuilder.AddColumn<DateTime>(
                name: "cerrada_en",
                table: "inscripcion",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "periodo_id",
                table: "inscripcion",
                type: "int",
                nullable: false,
                defaultValue: 0);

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
                oldComputedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");

            migrationBuilder.CreateTable(
                name: "periodo",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    clave = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false),
                    inicio = table.Column<DateTime>(type: "date", nullable: false),
                    fin = table.Column<DateTime>(type: "date", nullable: false),
                    solicitudes_desde = table.Column<DateTime>(type: "date", nullable: false),
                    solicitudes_hasta = table.Column<DateTime>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodo", x => x.id);
                    table.CheckConstraint("ck_periodo_fechas", "inicio < fin AND solicitudes_desde <= solicitudes_hasta");
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            // Escrito a mano: si ya había solicitudes (solo en bases de desarrollo), se asignan al
            // mismo semestre de prueba que crea InicializadorBaseDeDatos.
            migrationBuilder.Sql(
                "INSERT INTO periodo (clave, inicio, fin, solicitudes_desde, solicitudes_hasta) " +
                "SELECT '20271', CURDATE() - INTERVAL 1 MONTH, CURDATE() + INTERVAL 5 MONTH, " +
                "CURDATE() - INTERVAL 1 MONTH, CURDATE() + INTERVAL 5 MONTH " +
                "FROM DUAL WHERE EXISTS (SELECT 1 FROM inscripcion);");
            migrationBuilder.Sql("UPDATE inscripcion SET periodo_id = (SELECT MIN(id) FROM periodo);");

            migrationBuilder.CreateTable(
                name: "horario",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    periodo_id = table.Column<int>(type: "int", nullable: false),
                    actividad_id = table.Column<int>(type: "int", nullable: false),
                    modalidad_id = table.Column<int>(type: "int", nullable: true),
                    dia_semana = table.Column<int>(type: "int", nullable: false),
                    hora_inicio = table.Column<TimeSpan>(type: "time", nullable: false),
                    hora_fin = table.Column<TimeSpan>(type: "time", nullable: false),
                    lugar = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    vigente_desde = table.Column<DateTime>(type: "date", nullable: false),
                    activo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_horario", x => x.id);
                    table.CheckConstraint("ck_horario_dia", "dia_semana BETWEEN 1 AND 7");
                    table.CheckConstraint("ck_horario_horas", "hora_inicio < hora_fin");
                    table.ForeignKey(
                        name: "fk_horario_actividad_actividad_id",
                        column: x => x.actividad_id,
                        principalTable: "actividad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_horario_actividad_modalidad_modalidad_id",
                        column: x => x.modalidad_id,
                        principalTable: "actividad_modalidad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_horario_periodo_periodo_id",
                        column: x => x.periodo_id,
                        principalTable: "periodo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "sesion",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    horario_id = table.Column<int>(type: "int", nullable: false),
                    fecha = table.Column<DateTime>(type: "date", nullable: false),
                    registrada_por_id = table.Column<int>(type: "int", nullable: false),
                    registrada_en = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sesion", x => x.id);
                    table.ForeignKey(
                        name: "fk_sesion_horario_horario_id",
                        column: x => x.horario_id,
                        principalTable: "horario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sesion_usuario_gestion_registrada_por_id",
                        column: x => x.registrada_por_id,
                        principalTable: "usuario_gestion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "asistencia",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    sesion_id = table.Column<int>(type: "int", nullable: false),
                    inscripcion_id = table.Column<int>(type: "int", nullable: false),
                    presente = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asistencia", x => x.id);
                    table.ForeignKey(
                        name: "fk_asistencia_inscripciones_inscripcion_id",
                        column: x => x.inscripcion_id,
                        principalTable: "inscripcion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asistencia_sesiones_sesion_id",
                        column: x => x.sesion_id,
                        principalTable: "sesion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion",
                sql: "rol IN ('PRESIDENTE', 'PROFESOR', 'PAE', 'ADMIN')");

            migrationBuilder.CreateIndex(
                name: "ix_inscripcion_periodo_id",
                table: "inscripcion",
                column: "periodo_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion",
                sql: "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL) AND (estado <> 'NO_SE_PRESENTO' OR cerrada_en IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion",
                sql: "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA', 'NO_SE_PRESENTO')");

            migrationBuilder.CreateIndex(
                name: "ix_asistencia_inscripcion_id",
                table: "asistencia",
                column: "inscripcion_id");

            migrationBuilder.CreateIndex(
                name: "ix_asistencia_sesion_id_inscripcion_id",
                table: "asistencia",
                columns: new[] { "sesion_id", "inscripcion_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_horario_actividad_id",
                table: "horario",
                column: "actividad_id");

            migrationBuilder.CreateIndex(
                name: "ix_horario_modalidad_id",
                table: "horario",
                column: "modalidad_id");

            migrationBuilder.CreateIndex(
                name: "ix_horario_periodo_id_actividad_id",
                table: "horario",
                columns: new[] { "periodo_id", "actividad_id" });

            migrationBuilder.CreateIndex(
                name: "ix_periodo_clave",
                table: "periodo",
                column: "clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesion_horario_id_fecha",
                table: "sesion",
                columns: new[] { "horario_id", "fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesion_registrada_por_id",
                table: "sesion",
                column: "registrada_por_id");

            migrationBuilder.AddForeignKey(
                name: "fk_inscripcion_periodos_periodo_id",
                table: "inscripcion",
                column: "periodo_id",
                principalTable: "periodo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Escrito a mano: lo que la versión anterior no admite. No distinguía semestres, así que las
            // solicitudes de los que ya terminaron se cancelan; PROFESOR y PAE tienen los permisos de PRESIDENTE.
            migrationBuilder.Sql(
                "UPDATE inscripcion i JOIN periodo p ON p.id = i.periodo_id " +
                "SET i.estado = 'CANCELADA', i.cancelada_en = UTC_TIMESTAMP() " +
                "WHERE i.estado = 'NO_SE_PRESENTO' OR (i.estado <> 'CANCELADA' AND p.fin < CURDATE());");
            migrationBuilder.Sql("UPDATE usuario_gestion SET rol = 'PRESIDENTE' WHERE rol IN ('PROFESOR', 'PAE');");

            migrationBuilder.DropForeignKey(
                name: "fk_inscripcion_periodos_periodo_id",
                table: "inscripcion");

            migrationBuilder.DropTable(
                name: "asistencia");

            migrationBuilder.DropTable(
                name: "sesion");

            migrationBuilder.DropTable(
                name: "horario");

            migrationBuilder.DropTable(
                name: "periodo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion");

            migrationBuilder.DropIndex(
                name: "ix_inscripcion_periodo_id",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion");

            migrationBuilder.DropColumn(
                name: "cerrada_en",
                table: "inscripcion");

            // Antes de quitar periodo_id: la clave se calcula con ella.
            migrationBuilder.AlterColumn<string>(
                name: "clave_vigente",
                table: "inscripcion",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true,
                computedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END",
                oldClrType: typeof(string),
                oldType: "varchar(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO') THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");

            migrationBuilder.DropColumn(
                name: "periodo_id",
                table: "inscripcion");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_gestion_rol",
                table: "usuario_gestion",
                sql: "rol IN ('PRESIDENTE', 'ADMIN')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_datos_estado",
                table: "inscripcion",
                sql: "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inscripcion_estado",
                table: "inscripcion",
                sql: "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA')");
        }
    }
}
