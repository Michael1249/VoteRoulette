using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoviePickerApp.Migrations
{
    /// <inheritdoc />
    public partial class RemoveConnectionStateFromParticipant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RoomParticipants_RoomId_IsConnected",
                table: "RoomParticipants");

            migrationBuilder.DropColumn(
                name: "IsConnected",
                table: "RoomParticipants");

            migrationBuilder.DropColumn(
                name: "LastActivityAt",
                table: "RoomParticipants");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsConnected",
                table: "RoomParticipants",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastActivityAt",
                table: "RoomParticipants",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_RoomParticipants_RoomId_IsConnected",
                table: "RoomParticipants",
                columns: new[] { "RoomId", "IsConnected" });
        }
    }
}
