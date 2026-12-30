using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WaterFlow.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class MembershipLastSignedInAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSignedInAt",
                table: "Memberships",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastSignedInAt",
                table: "Memberships");
        }
    }
}
