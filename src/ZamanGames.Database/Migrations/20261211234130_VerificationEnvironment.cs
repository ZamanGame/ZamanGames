using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZamanGames.Database.Migrations
{
    /// <inheritdoc />
    public partial class VerificationEnvironment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Environment",
                table: "CoreVerifications",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Every proof row written before this column existed came from a session run under Wine,
            // and a Wine run is not proof for the machine the app ships to. Mark those rows, then
            // take back the status they granted so no console claims to work on Windows until a
            // native Windows run says so.
            migrationBuilder.Sql("UPDATE \"CoreVerifications\" SET \"Environment\" = 1;");
            migrationBuilder.Sql(
                "UPDATE \"ConsoleSystems\" SET \"SupportStatus\" = 'InDevelopment' WHERE \"SupportStatus\" = 'Supported' " +
                "AND \"Id\" NOT IN (SELECT \"ConsoleSystemId\" FROM \"CoreVerifications\" WHERE \"Environment\" = 0);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Environment",
                table: "CoreVerifications");
        }
    }
}
