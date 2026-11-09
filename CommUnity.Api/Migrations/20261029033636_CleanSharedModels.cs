using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommUnity.Api.Migrations
{
    /// <inheritdoc />
    public partial class CleanSharedModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Votes",
                table: "Users");

            migrationBuilder.RenameColumn(
                name: "Title",
                table: "Users",
                newName: "Username");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "Users",
                newName: "Role");

            migrationBuilder.RenameColumn(
                name: "ImageUrl",
                table: "Users",
                newName: "PasswordHash");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Users",
                newName: "Email");

            migrationBuilder.RenameColumn(
                name: "DateSubmitted",
                table: "Users",
                newName: "DateCreated");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Username",
                table: "Users",
                newName: "Title");

            migrationBuilder.RenameColumn(
                name: "Role",
                table: "Users",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "PasswordHash",
                table: "Users",
                newName: "ImageUrl");

            migrationBuilder.RenameColumn(
                name: "Email",
                table: "Users",
                newName: "Description");

            migrationBuilder.RenameColumn(
                name: "DateCreated",
                table: "Users",
                newName: "DateSubmitted");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Users",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Users",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Users",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "Votes",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }
    }
}
