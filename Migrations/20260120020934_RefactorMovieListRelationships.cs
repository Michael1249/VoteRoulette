using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoviePickerApp.Migrations
{
    /// <inheritdoc />
    public partial class RefactorMovieListRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Movies_MovieLists_ListId",
                table: "Movies");

            migrationBuilder.DropIndex(
                name: "IX_Movies_ListId",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "ListId",
                table: "Movies");

            migrationBuilder.CreateTable(
                name: "MovieListItems",
                columns: table => new
                {
                    MovieListItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MovieListId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MovieId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieListItems", x => x.MovieListItemId);
                    table.ForeignKey(
                        name: "FK_MovieListItems_MovieLists_MovieListId",
                        column: x => x.MovieListId,
                        principalTable: "MovieLists",
                        principalColumn: "ListId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MovieListItems_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "MovieId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovieListItems_MovieId",
                table: "MovieListItems",
                column: "MovieId");

            migrationBuilder.CreateIndex(
                name: "IX_MovieListItems_MovieListId",
                table: "MovieListItems",
                column: "MovieListId");

            migrationBuilder.CreateIndex(
                name: "IX_MovieListItems_MovieListId_MovieId",
                table: "MovieListItems",
                columns: new[] { "MovieListId", "MovieId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovieListItems");

            migrationBuilder.AddColumn<Guid>(
                name: "ListId",
                table: "Movies",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Movies_ListId",
                table: "Movies",
                column: "ListId");

            migrationBuilder.AddForeignKey(
                name: "FK_Movies_MovieLists_ListId",
                table: "Movies",
                column: "ListId",
                principalTable: "MovieLists",
                principalColumn: "ListId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
