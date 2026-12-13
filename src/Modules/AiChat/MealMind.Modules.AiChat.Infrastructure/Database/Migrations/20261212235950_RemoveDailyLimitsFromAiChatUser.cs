using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MealMind.Modules.AiChat.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDailyLimitsFromAiChatUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DailyImageAnalysisLimit",
                schema: "aichat",
                table: "AiChatUsers");

            migrationBuilder.DropColumn(
                name: "DailyPromptsLimit",
                schema: "aichat",
                table: "AiChatUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DailyImageAnalysisLimit",
                schema: "aichat",
                table: "AiChatUsers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DailyPromptsLimit",
                schema: "aichat",
                table: "AiChatUsers",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
