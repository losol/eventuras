using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eventuras.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationPaymentMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrganizationPaymentMethods",
                columns: table => new
                {
                    OrganizationId = table.Column<int>(type: "integer", nullable: false),
                    Provider = table.Column<int>(type: "integer", nullable: false),
                    Uuid = table.Column<Guid>(type: "uuid", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    AdminOnly = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationPaymentMethods", x => new { x.OrganizationId, x.Provider });
                    table.ForeignKey(
                        name: "FK_OrganizationPaymentMethods_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationPaymentMethods_PaymentMethods_Provider",
                        column: x => x.Provider,
                        principalTable: "PaymentMethods",
                        principalColumn: "Provider",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPaymentMethods_Provider",
                table: "OrganizationPaymentMethods",
                column: "Provider");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPaymentMethods_Uuid",
                table: "OrganizationPaymentMethods",
                column: "Uuid",
                unique: true);

            // Each existing organization starts with the global methods as they are now.
            migrationBuilder.Sql("""
                ALTER TABLE "OrganizationPaymentMethods" ALTER COLUMN "Uuid" SET DEFAULT uuidv7();

                INSERT INTO "OrganizationPaymentMethods" ("OrganizationId", "Provider", "Active", "AdminOnly", "IsDefault")
                SELECT o."OrganizationId", p."Provider", p."Active", p."AdminOnly", p."IsDefault"
                FROM "Organizations" o
                CROSS JOIN "PaymentMethods" p
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationPaymentMethods");
        }
    }
}
