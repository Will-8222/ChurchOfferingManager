using ChurchOfferingManager.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchOfferingManager.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209000000_AddNavigationBranding")]
public class AddNavigationBranding : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ShowNavigationLogo",
            table: "ChurchSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "ShowNavigationChurchName",
            table: "ChurchSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: true);

        migrationBuilder.Sql("UPDATE \"ChurchSettings\" SET \"ShowNavigationLogo\" = \"ShowBranding\", \"ShowNavigationChurchName\" = \"ShowBranding\";");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ShowNavigationLogo", table: "ChurchSettings");
        migrationBuilder.DropColumn(name: "ShowNavigationChurchName", table: "ChurchSettings");
    }
}
