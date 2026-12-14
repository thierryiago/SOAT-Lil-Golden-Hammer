using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Oficina.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewRelationalModelIndexesAndConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BudgetParts_Parts_PartId",
                table: "BudgetParts");

            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Customers_CustomerId",
                table: "Budgets");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetWorkshopServices_WorkshopServices_WorkshopServiceId",
                table: "BudgetWorkshopServices");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrderPart_Parts_PartId",
                table: "ServiceOrderPart");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrders_Customers_CustomerId",
                table: "ServiceOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrderWorkshops_WorkshopServices_WorkshopServiceId",
                table: "ServiceOrderWorkshops");

            migrationBuilder.DropForeignKey(
                name: "FK_StockParts_Parts_PartId",
                table: "StockParts");

            migrationBuilder.DropForeignKey(
                name: "FK_Vehicles_Customers_CustomerId",
                table: "Vehicles");

            migrationBuilder.DropIndex(
                name: "IX_StockParts_PartId",
                table: "StockParts");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrderHistories_OrderServiceId",
                table: "ServiceOrderHistories");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Vehicles",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "ServiceOrders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "StatusName",
                table: "ServiceOrderHistories",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Kind",
                table: "Parts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkshopServices_EstimatedDurationMinutes",
                table: "WorkshopServices",
                sql: "\"EstimatedDurationMinutes\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkshopServices_UnitPrice",
                table: "WorkshopServices",
                sql: "\"UnitPrice\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Plate",
                table: "Vehicles",
                column: "Plate",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockParts_PartId",
                table: "StockParts",
                column: "PartId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockParts_Quantity",
                table: "StockParts",
                sql: "\"Quantity\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_Status_CreatedAt",
                table: "ServiceOrders",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Status",
                table: "ServiceOrders",
                sql: "\"Status\" IN ('Created', 'Received', 'InDiagnosis', 'AwaitingApproval', 'InExecution', 'Finalized', 'Delivered', 'Rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_TotalParts",
                table: "ServiceOrders",
                sql: "\"TotalParts\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrderPart_QuantityUsed",
                table: "ServiceOrderPart",
                sql: "\"QuantityUsed\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrderHistories_OrderServiceId_CreatedDate",
                table: "ServiceOrderHistories",
                columns: new[] { "OrderServiceId", "CreatedDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrderHistories_StatusName",
                table: "ServiceOrderHistories",
                sql: "\"StatusName\" IN ('Created', 'Received', 'InDiagnosis', 'AwaitingApproval', 'InExecution', 'Finalized', 'Delivered', 'Rejected', 'Unknown')");

            migrationBuilder.CreateIndex(
                name: "IX_Parts_Code",
                table: "Parts",
                column: "Code",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parts_UnitPrice",
                table: "Parts",
                sql: "\"UnitPrice\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_Document",
                table: "Customers",
                column: "Document",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_BudgetWorkshopServices_UnitPrice",
                table: "BudgetWorkshopServices",
                sql: "\"UnitPrice\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Budgets_TotalValue",
                table: "Budgets",
                sql: "\"TotalValue\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BudgetParts_Quantity",
                table: "BudgetParts",
                sql: "\"Quantity\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BudgetParts_UnitPrice",
                table: "BudgetParts",
                sql: "\"UnitPrice\" >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetParts_Parts_PartId",
                table: "BudgetParts",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Customers_CustomerId",
                table: "Budgets",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetWorkshopServices_WorkshopServices_WorkshopServiceId",
                table: "BudgetWorkshopServices",
                column: "WorkshopServiceId",
                principalTable: "WorkshopServices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrderPart_Parts_PartId",
                table: "ServiceOrderPart",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrders_Customers_CustomerId",
                table: "ServiceOrders",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrderWorkshops_WorkshopServices_WorkshopServiceId",
                table: "ServiceOrderWorkshops",
                column: "WorkshopServiceId",
                principalTable: "WorkshopServices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockParts_Parts_PartId",
                table: "StockParts",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicles_Customers_CustomerId",
                table: "Vehicles",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BudgetParts_Parts_PartId",
                table: "BudgetParts");

            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Customers_CustomerId",
                table: "Budgets");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetWorkshopServices_WorkshopServices_WorkshopServiceId",
                table: "BudgetWorkshopServices");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrderPart_Parts_PartId",
                table: "ServiceOrderPart");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrders_Customers_CustomerId",
                table: "ServiceOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrderWorkshops_WorkshopServices_WorkshopServiceId",
                table: "ServiceOrderWorkshops");

            migrationBuilder.DropForeignKey(
                name: "FK_StockParts_Parts_PartId",
                table: "StockParts");

            migrationBuilder.DropForeignKey(
                name: "FK_Vehicles_Customers_CustomerId",
                table: "Vehicles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkshopServices_EstimatedDurationMinutes",
                table: "WorkshopServices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkshopServices_UnitPrice",
                table: "WorkshopServices");

            migrationBuilder.DropIndex(
                name: "IX_Vehicles_Plate",
                table: "Vehicles");

            migrationBuilder.DropIndex(
                name: "IX_StockParts_PartId",
                table: "StockParts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockParts_Quantity",
                table: "StockParts");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_Status_CreatedAt",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Status",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_TotalParts",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrderPart_QuantityUsed",
                table: "ServiceOrderPart");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrderHistories_OrderServiceId_CreatedDate",
                table: "ServiceOrderHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrderHistories_StatusName",
                table: "ServiceOrderHistories");

            migrationBuilder.DropIndex(
                name: "IX_Parts_Code",
                table: "Parts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Parts_UnitPrice",
                table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_Customers_Document",
                table: "Customers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BudgetWorkshopServices_UnitPrice",
                table: "BudgetWorkshopServices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Budgets_TotalValue",
                table: "Budgets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BudgetParts_Quantity",
                table: "BudgetParts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BudgetParts_UnitPrice",
                table: "BudgetParts");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Vehicles",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "ServiceOrders",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "StatusName",
                table: "ServiceOrderHistories",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "Kind",
                table: "Parts",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.CreateIndex(
                name: "IX_StockParts_PartId",
                table: "StockParts",
                column: "PartId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrderHistories_OrderServiceId",
                table: "ServiceOrderHistories",
                column: "OrderServiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetParts_Parts_PartId",
                table: "BudgetParts",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Customers_CustomerId",
                table: "Budgets",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetWorkshopServices_WorkshopServices_WorkshopServiceId",
                table: "BudgetWorkshopServices",
                column: "WorkshopServiceId",
                principalTable: "WorkshopServices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrderPart_Parts_PartId",
                table: "ServiceOrderPart",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrders_Customers_CustomerId",
                table: "ServiceOrders",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrderWorkshops_WorkshopServices_WorkshopServiceId",
                table: "ServiceOrderWorkshops",
                column: "WorkshopServiceId",
                principalTable: "WorkshopServices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockParts_Parts_PartId",
                table: "StockParts",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicles_Customers_CustomerId",
                table: "Vehicles",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
