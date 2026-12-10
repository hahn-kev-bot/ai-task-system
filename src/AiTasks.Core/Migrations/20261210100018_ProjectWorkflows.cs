using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiTasks.Core.Migrations
{
    /// <inheritdoc />
    public partial class ProjectWorkflows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Client",
                table: "Project",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stage",
                table: "Project",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StageSince",
                table: "Project",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Workflow",
                table: "Project",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "TaskId",
                table: "Link",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "Link",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Link_ProjectId",
                table: "Link",
                column: "ProjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Link_ProjectId",
                table: "Link");

            migrationBuilder.DropColumn(
                name: "Client",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "Stage",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "StageSince",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "Workflow",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Link");

            migrationBuilder.AlterColumn<Guid>(
                name: "TaskId",
                table: "Link",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);
        }
    }
}
