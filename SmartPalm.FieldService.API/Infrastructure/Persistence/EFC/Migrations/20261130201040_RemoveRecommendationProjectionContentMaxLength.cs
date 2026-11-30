using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPalm.FieldService.Infrastructure.Persistence.EFC.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRecommendationProjectionContentMaxLength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "content",
                schema: "field",
                table: "recommendation_projections",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "content",
                schema: "field",
                table: "recommendation_projections",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
        }
    }
}
