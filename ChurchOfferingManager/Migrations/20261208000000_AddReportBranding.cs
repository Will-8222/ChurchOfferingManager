using ChurchOfferingManager.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchOfferingManager.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261208000000_AddReportBranding")]
public class AddReportBranding : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ShowReportLogo",
            table: "ChurchSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "ShowReportChurchName",
            table: "ChurchSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: true);

        migrationBuilder.Sql("UPDATE \"ChurchSettings\" SET \"ShowReportChurchName\" = \"ShowBranding\";");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ShowReportLogo", table: "ChurchSettings");
        migrationBuilder.DropColumn(name: "ShowReportChurchName", table: "ChurchSettings");
    }
}
