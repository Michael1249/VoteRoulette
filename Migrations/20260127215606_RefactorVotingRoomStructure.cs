using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoviePickerApp.Migrations
{
    /// <inheritdoc />
    public partial class RefactorVotingRoomStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_VotingRooms_Movies_SelectedMovieId",
                table: "VotingRooms");

            migrationBuilder.DropTable(
                name: "SessionHistory");

            migrationBuilder.DropTable(
                name: "VetoHistory");

            migrationBuilder.DropIndex(
                name: "IX_VotingRooms_ListId",
                table: "VotingRooms");

            migrationBuilder.DropIndex(
                name: "IX_VotingRooms_SelectedMovieId",
                table: "VotingRooms");

            migrationBuilder.DropIndex(
                name: "IX_RoomParticipants_ConnectionId",
                table: "RoomParticipants");

            migrationBuilder.DropColumn(
                name: "CountdownDurationSeconds",
                table: "VotingRooms");

            migrationBuilder.DropColumn(
                name: "CountdownStartedAt",
                table: "VotingRooms");

            migrationBuilder.DropColumn(
                name: "RoomState",
                table: "VotingRooms");

            migrationBuilder.DropColumn(
                name: "SelectedMovieId",
                table: "VotingRooms");

            migrationBuilder.DropColumn(
                name: "VetoPointsPerUser",
                table: "VotingRooms");

            migrationBuilder.DropColumn(
                name: "ConnectionId",
                table: "RoomParticipants");

            migrationBuilder.RenameColumn(
                name: "LastSeenAt",
                table: "RoomParticipants",
                newName: "LastActivityAt");

            migrationBuilder.CreateTable(
                name: "CastedVetos",
                columns: table => new
                {
                    VetoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MovieId = table.Column<Guid>(type: "TEXT", nullable: false),
                    VetoedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsPreemptive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CandidateStateAtVeto = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CastedVetos", x => x.VetoId);
                    table.ForeignKey(
                        name: "FK_CastedVetos_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "MovieId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CastedVetos_RoomParticipants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalTable: "RoomParticipants",
                        principalColumn: "ParticipantId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CastedVetos_VotingRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "VotingRooms",
                        principalColumn: "RoomId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoomActions",
                columns: table => new
                {
                    ActionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InitiatedBy = table.Column<Guid>(type: "TEXT", nullable: true),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TargetMovieId = table.Column<Guid>(type: "TEXT", nullable: true),
                    TargetParticipantId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Metadata = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomActions", x => x.ActionId);
                    table.ForeignKey(
                        name: "FK_RoomActions_Movies_TargetMovieId",
                        column: x => x.TargetMovieId,
                        principalTable: "Movies",
                        principalColumn: "MovieId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RoomActions_RoomParticipants_InitiatedBy",
                        column: x => x.InitiatedBy,
                        principalTable: "RoomParticipants",
                        principalColumn: "ParticipantId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RoomActions_RoomParticipants_TargetParticipantId",
                        column: x => x.TargetParticipantId,
                        principalTable: "RoomParticipants",
                        principalColumn: "ParticipantId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RoomActions_VotingRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "VotingRooms",
                        principalColumn: "RoomId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VotingRooms_ListId",
                table: "VotingRooms",
                column: "ListId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CastedVetos_MovieId",
                table: "CastedVetos",
                column: "MovieId");

            migrationBuilder.CreateIndex(
                name: "IX_CastedVetos_MovieId_IsActive",
                table: "CastedVetos",
                columns: new[] { "MovieId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_CastedVetos_ParticipantId",
                table: "CastedVetos",
                column: "ParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_CastedVetos_RoomId",
                table: "CastedVetos",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_CastedVetos_VetoedAt",
                table: "CastedVetos",
                column: "VetoedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_InitiatedBy",
                table: "RoomActions",
                column: "InitiatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_OccurredAt",
                table: "RoomActions",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_RoomId",
                table: "RoomActions",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_RoomId_ActionType",
                table: "RoomActions",
                columns: new[] { "RoomId", "ActionType" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_TargetMovieId",
                table: "RoomActions",
                column: "TargetMovieId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomActions_TargetParticipantId",
                table: "RoomActions",
                column: "TargetParticipantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CastedVetos");

            migrationBuilder.DropTable(
                name: "RoomActions");

            migrationBuilder.DropIndex(
                name: "IX_VotingRooms_ListId",
                table: "VotingRooms");

            migrationBuilder.RenameColumn(
                name: "LastActivityAt",
                table: "RoomParticipants",
                newName: "LastSeenAt");

            migrationBuilder.AddColumn<int>(
                name: "CountdownDurationSeconds",
                table: "VotingRooms",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CountdownStartedAt",
                table: "VotingRooms",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoomState",
                table: "VotingRooms",
                type: "TEXT",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SelectedMovieId",
                table: "VotingRooms",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VetoPointsPerUser",
                table: "VotingRooms",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ConnectionId",
                table: "RoomParticipants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SessionHistory",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WinnerMovieId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConcludedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ParticipantCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SpinCount = table.Column<int>(type: "INTEGER", nullable: false),
                    VetosUsed = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionHistory", x => x.HistoryId);
                    table.ForeignKey(
                        name: "FK_SessionHistory_Movies_WinnerMovieId",
                        column: x => x.WinnerMovieId,
                        principalTable: "Movies",
                        principalColumn: "MovieId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SessionHistory_VotingRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "VotingRooms",
                        principalColumn: "RoomId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VetoHistory",
                columns: table => new
                {
                    VetoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MovieId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomStateAtVeto = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    VetoedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VetoHistory", x => x.VetoId);
                    table.ForeignKey(
                        name: "FK_VetoHistory_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "MovieId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VetoHistory_RoomParticipants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalTable: "RoomParticipants",
                        principalColumn: "ParticipantId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VetoHistory_VotingRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "VotingRooms",
                        principalColumn: "RoomId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VotingRooms_ListId",
                table: "VotingRooms",
                column: "ListId");

            migrationBuilder.CreateIndex(
                name: "IX_VotingRooms_SelectedMovieId",
                table: "VotingRooms",
                column: "SelectedMovieId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomParticipants_ConnectionId",
                table: "RoomParticipants",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionHistory_ConcludedAt",
                table: "SessionHistory",
                column: "ConcludedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SessionHistory_RoomId",
                table: "SessionHistory",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionHistory_WinnerMovieId",
                table: "SessionHistory",
                column: "WinnerMovieId");

            migrationBuilder.CreateIndex(
                name: "IX_VetoHistory_MovieId",
                table: "VetoHistory",
                column: "MovieId");

            migrationBuilder.CreateIndex(
                name: "IX_VetoHistory_ParticipantId",
                table: "VetoHistory",
                column: "ParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_VetoHistory_RoomId",
                table: "VetoHistory",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_VetoHistory_VetoedAt",
                table: "VetoHistory",
                column: "VetoedAt");

            migrationBuilder.AddForeignKey(
                name: "FK_VotingRooms_Movies_SelectedMovieId",
                table: "VotingRooms",
                column: "SelectedMovieId",
                principalTable: "Movies",
                principalColumn: "MovieId",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
