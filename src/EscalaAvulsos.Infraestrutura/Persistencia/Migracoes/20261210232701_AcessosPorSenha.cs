using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EscalaAvulsos.Infraestrutura.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class AcessosPorSenha : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "acessos",
                schema: "escala",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    login = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    papel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    matricula = table.Column<int>(type: "integer", nullable: true),
                    cnpj = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                    senha = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    falhas_seguidas = table.Column<int>(type: "integer", nullable: false),
                    bloqueado_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    senha_trocada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultima_entrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acessos", x => x.id);
                    table.CheckConstraint("ck_acessos_cnpj", "(papel = 'Operador') = (cnpj is not null) and (cnpj is null or cnpj ~ '^[0-9]{14}$')");
                    table.CheckConstraint("ck_acessos_falhas_seguidas", "falhas_seguidas between 0 and 4");
                    table.CheckConstraint("ck_acessos_matricula", "(papel = 'Trabalhador') = (matricula is not null)");
                    table.CheckConstraint("ck_acessos_papel", "papel in ('Trabalhador', 'Escalador', 'Operador')");
                    table.CheckConstraint("ck_acessos_senha", "senha like 'pbkdf2-sha512$%'");
                });

            migrationBuilder.CreateIndex(
                name: "ux_acessos_login",
                schema: "escala",
                table: "acessos",
                column: "login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_acessos_matricula",
                schema: "escala",
                table: "acessos",
                column: "matricula",
                unique: true,
                filter: "matricula is not null");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acessos",
                schema: "escala");
        }
    }
}
