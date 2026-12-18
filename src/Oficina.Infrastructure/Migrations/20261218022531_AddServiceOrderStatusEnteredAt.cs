using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Oficina.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceOrderStatusEnteredAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StatusEnteredAt",
                table: "ServiceOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "ServiceOrders"
                SET "StatusEnteredAt" = "CreatedAt"
                WHERE "Status" = 'Created';

                UPDATE "ServiceOrders" AS orders
                SET "StatusEnteredAt" = history."CreatedDate"
                FROM (
                    SELECT DISTINCT ON ("OrderServiceId") "OrderServiceId", "StatusName", "CreatedDate"
                    FROM "ServiceOrderHistories"
                    ORDER BY "OrderServiceId", "CreatedDate" DESC, "Id" DESC
                ) AS history
                WHERE orders."Id" = history."OrderServiceId"
                  AND orders."Status" <> 'Created'
                  AND orders."Status" = history."StatusName"
                  AND history."CreatedDate" >= orders."CreatedAt"
                  AND history."CreatedDate" <= CURRENT_TIMESTAMP;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StatusEnteredAt",
                table: "ServiceOrders");
        }
    }
}
