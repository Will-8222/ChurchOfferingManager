using ChurchOfferingManager.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchOfferingManager.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261210000000_AddOptionalOfferingTypes")]
public class AddOptionalOfferingTypes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "EnableLoanOffering", table: "ChurchSettings", type: "INTEGER", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "EnableSchoolOffering", table: "ChurchSettings", type: "INTEGER", nullable: false, defaultValue: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "EnableLoanOffering", table: "ChurchSettings");
        migrationBuilder.DropColumn(name: "EnableSchoolOffering", table: "ChurchSettings");
    }
}
