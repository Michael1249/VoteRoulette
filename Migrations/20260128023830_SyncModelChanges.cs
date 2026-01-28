using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoviePickerApp.Migrations
{
    /// <inheritdoc />
    public partial class SyncModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MovieListItems_Movies_MovieId",
                table: "MovieListItems");

            migrationBuilder.DropIndex(
                name: "IX_Movies_ExternalMovieId",
                table: "Movies");

            migrationBuilder.CreateIndex(
                name: "IX_Movies_ExternalMovieId",
                table: "Movies",
                column: "ExternalMovieId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MovieListItems_Movies_MovieId",
                table: "MovieListItems",
                column: "MovieId",
                principalTable: "Movies",
                principalColumn: "MovieId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MovieListItems_Movies_MovieId",
                table: "MovieListItems");

            migrationBuilder.DropIndex(
                name: "IX_Movies_ExternalMovieId",
                table: "Movies");

            migrationBuilder.CreateIndex(
                name: "IX_Movies_ExternalMovieId",
                table: "Movies",
                column: "ExternalMovieId");

            migrationBuilder.AddForeignKey(
                name: "FK_MovieListItems_Movies_MovieId",
                table: "MovieListItems",
                column: "MovieId",
                principalTable: "Movies",
                principalColumn: "MovieId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
