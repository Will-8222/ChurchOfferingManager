using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchOfferingManager.Migrations;

public partial class InitialOfferingEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OfferingEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                OfferingDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                OfferingType = table.Column<string>(type: "TEXT", nullable: false),
                WeekNumber = table.Column<int>(type: "INTEGER", nullable: true),
                Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                Notes = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OfferingEntries", x => x.Id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "OfferingEntries");
    }
}
