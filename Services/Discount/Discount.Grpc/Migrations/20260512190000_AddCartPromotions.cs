using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Discount.Grpc.Migrations;

/// <inheritdoc />
public partial class AddCartPromotions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CartPromotions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                PercentOff = table.Column<int>(type: "INTEGER", nullable: false),
                CouponId = table.Column<int>(type: "INTEGER", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CartPromotions", x => x.Id);
                table.ForeignKey(
                    name: "FK_CartPromotions_Coupons_CouponId",
                    column: x => x.CouponId,
                    principalTable: "Coupons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CartPromotions_Code",
            table: "CartPromotions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CartPromotions_CouponId",
            table: "CartPromotions",
            column: "CouponId",
            unique: true);

        migrationBuilder.InsertData(
            table: "CartPromotions",
            columns: new[] { "Id", "Code", "PercentOff", "CouponId" },
            values: new object[,]
            {
                { 1001, "SAVE10", 10, null },
                { 1002, "WELCOME15", 15, null },
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CartPromotions");
    }
}
