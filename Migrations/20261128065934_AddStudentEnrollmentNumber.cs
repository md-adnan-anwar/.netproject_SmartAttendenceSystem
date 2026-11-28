using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartAttendance.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentEnrollmentNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EnrollmentNumber",
                table: "AspNetUsers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_EnrollmentNumber",
                table: "AspNetUsers",
                column: "EnrollmentNumber",
                unique: true,
                filter: "[EnrollmentNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_EnrollmentNumber",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "EnrollmentNumber",
                table: "AspNetUsers");
        }
    }
}
