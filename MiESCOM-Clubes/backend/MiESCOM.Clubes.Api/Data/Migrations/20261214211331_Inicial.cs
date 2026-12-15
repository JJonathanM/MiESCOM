using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace MiESCOM.Clubes.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "actividad",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    slug = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    categoria = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    tipo = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    descripcion = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    activa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_actividad", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "actividad_modalidad",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    actividad_id = table.Column<int>(type: "int", nullable: false),
                    slug = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_actividad_modalidad", x => x.id);
                    table.ForeignKey(
                        name: "fk_actividad_modalidad_actividad_actividad_id",
                        column: x => x.actividad_id,
                        principalTable: "actividad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "usuario_gestion",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    correo = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: false),
                    nombre = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    rol = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    actividad_id = table.Column<int>(type: "int", nullable: true),
                    password_hash = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    activo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario_gestion", x => x.id);
                    table.ForeignKey(
                        name: "fk_usuario_gestion_actividad_actividad_id",
                        column: x => x.actividad_id,
                        principalTable: "actividad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "inscripcion",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    actividad_id = table.Column<int>(type: "int", nullable: false),
                    modalidad_id = table.Column<int>(type: "int", nullable: true),
                    boleta = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    nombre_alumno = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    estado = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    solicitada_en = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    cita_fecha_hora = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    cita_lugar = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    cita_mensaje = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    aceptada_en = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    cancelada_en = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inscripcion", x => x.id);
                    table.ForeignKey(
                        name: "fk_inscripcion_actividad_actividad_id",
                        column: x => x.actividad_id,
                        principalTable: "actividad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inscripcion_actividad_modalidad_modalidad_id",
                        column: x => x.modalidad_id,
                        principalTable: "actividad_modalidad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "ix_actividad_slug",
                table: "actividad",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_actividad_modalidad_actividad_id_slug",
                table: "actividad_modalidad",
                columns: new[] { "actividad_id", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inscripcion_actividad_id_estado",
                table: "inscripcion",
                columns: new[] { "actividad_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_inscripcion_boleta_actividad_id_modalidad_id",
                table: "inscripcion",
                columns: new[] { "boleta", "actividad_id", "modalidad_id" });

            migrationBuilder.CreateIndex(
                name: "ix_inscripcion_modalidad_id",
                table: "inscripcion",
                column: "modalidad_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_gestion_actividad_id",
                table: "usuario_gestion",
                column: "actividad_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_gestion_correo",
                table: "usuario_gestion",
                column: "correo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inscripcion");

            migrationBuilder.DropTable(
                name: "usuario_gestion");

            migrationBuilder.DropTable(
                name: "actividad_modalidad");

            migrationBuilder.DropTable(
                name: "actividad");
        }
    }
}
