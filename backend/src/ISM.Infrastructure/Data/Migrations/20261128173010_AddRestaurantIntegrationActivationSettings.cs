using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ISM.Infrastructure.Data.Migrations;

public partial class AddRestaurantIntegrationActivationSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IFoodIntegrationEnabled",
            table: "restaurants",
            type: "tinyint(1)",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "SpreadsheetImportEnabled",
            table: "restaurants",
            type: "tinyint(1)",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "TelegramIntegrationEnabled",
            table: "restaurants",
            type: "tinyint(1)",
            nullable: false,
            defaultValue: true);

        migrationBuilder.Sql("UPDATE restaurants SET IFoodIntegrationEnabled = 1 WHERE IFoodClientId IS NOT NULL AND IFoodClientId <> '' AND IFoodClientSecret IS NOT NULL AND IFoodClientSecret <> '' AND IFoodMerchantId IS NOT NULL AND IFoodMerchantId <> '';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "IFoodIntegrationEnabled", table: "restaurants");
        migrationBuilder.DropColumn(name: "SpreadsheetImportEnabled", table: "restaurants");
        migrationBuilder.DropColumn(name: "TelegramIntegrationEnabled", table: "restaurants");
    }
}
