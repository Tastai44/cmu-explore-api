using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CmuExplore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ParticipantsMayBeGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_event_participants_users_user_id",
                table: "event_participants");

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_users_action_to_id",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "fk_post_participants_users_user_id",
                table: "post_participants");

            migrationBuilder.DropIndex(
                name: "ix_notifications_action_to_id",
                table: "notifications");

            migrationBuilder.RenameColumn(
                name: "user_id",
                table: "post_participants",
                newName: "participant_id");

            migrationBuilder.RenameIndex(
                name: "ix_post_participants_user_id",
                table: "post_participants",
                newName: "ix_post_participants_participant_id");

            migrationBuilder.RenameColumn(
                name: "action_to_id",
                table: "notifications",
                newName: "action_to");

            migrationBuilder.RenameColumn(
                name: "user_id",
                table: "event_participants",
                newName: "participant_id");

            migrationBuilder.RenameIndex(
                name: "ix_event_participants_user_id",
                table: "event_participants",
                newName: "ix_event_participants_participant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "participant_id",
                table: "post_participants",
                newName: "user_id");

            migrationBuilder.RenameIndex(
                name: "ix_post_participants_participant_id",
                table: "post_participants",
                newName: "ix_post_participants_user_id");

            migrationBuilder.RenameColumn(
                name: "action_to",
                table: "notifications",
                newName: "action_to_id");

            migrationBuilder.RenameColumn(
                name: "participant_id",
                table: "event_participants",
                newName: "user_id");

            migrationBuilder.RenameIndex(
                name: "ix_event_participants_participant_id",
                table: "event_participants",
                newName: "ix_event_participants_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_action_to_id",
                table: "notifications",
                column: "action_to_id");

            migrationBuilder.AddForeignKey(
                name: "fk_event_participants_users_user_id",
                table: "event_participants",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_users_action_to_id",
                table: "notifications",
                column: "action_to_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_post_participants_users_user_id",
                table: "post_participants",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
