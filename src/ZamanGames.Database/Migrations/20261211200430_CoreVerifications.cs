using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZamanGames.Database.Migrations
{
    /// <inheritdoc />
    public partial class CoreVerifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CoreVerifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConsoleSystemId = table.Column<int>(type: "INTEGER", nullable: false),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: true),
                    GameTitle = table.Column<string>(type: "TEXT", nullable: false),
                    CoreId = table.Column<string>(type: "TEXT", nullable: false),
                    FramesDelivered = table.Column<int>(type: "INTEGER", nullable: false),
                    ActualFps = table.Column<double>(type: "REAL", nullable: false),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Evidence = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoreVerifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoreVerifications_ConsoleSystems_ConsoleSystemId",
                        column: x => x.ConsoleSystemId,
                        principalTable: "ConsoleSystems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CoreVerifications_ConsoleSystemId_VerifiedAtUtc",
                table: "CoreVerifications",
                columns: new[] { "ConsoleSystemId", "VerifiedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoreVerifications");
        }
    }
}
