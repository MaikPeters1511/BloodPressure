using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214112309_AddPushDevices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DeviceRegistration",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                Platform = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Token = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                P256dh = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Auth = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Culture = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeviceRegistration", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PushDelivery",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeviceRegistrationId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                LastError = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushDelivery", x => x.Id);
                table.ForeignKey(
                    name: "FK_PushDelivery_DeviceRegistration_DeviceRegistrationId",
                    column: x => x.DeviceRegistrationId,
                    principalTable: "DeviceRegistration",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PushDelivery_Notification_NotificationId",
                    column: x => x.NotificationId,
                    principalTable: "Notification",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceRegistration_Token",
            table: "DeviceRegistration",
            column: "Token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceRegistration_UserId",
            table: "DeviceRegistration",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PushDelivery_DeviceRegistrationId",
            table: "PushDelivery",
            column: "DeviceRegistrationId");

        migrationBuilder.CreateIndex(
            name: "IX_PushDelivery_NotificationId",
            table: "PushDelivery",
            column: "NotificationId");

        migrationBuilder.CreateIndex(
            name: "IX_PushDelivery_Status_NextAttemptAt",
            table: "PushDelivery",
            columns: new[] { "Status", "NextAttemptAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PushDelivery");

        migrationBuilder.DropTable(
            name: "DeviceRegistration");
    }
}
