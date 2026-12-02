using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iExam.Hosts.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class Phase6Credentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ntf");

            migrationBuilder.CreateTable(
                name: "AdmitCards",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RegistrationId = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    PdfFileId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmitCards", x => x.Id);
                    table.UniqueConstraint("AK_AdmitCards_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "Attendance",
                schema: "reg",
                columns: table => new
                {
                    RegistrationId = table.Column<long>(type: "bigint", nullable: false),
                    ExamVenueId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    MarkedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MarkedBy = table.Column<long>(type: "bigint", nullable: true),
                    Method = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attendance", x => x.RegistrationId);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceEvents",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RegistrationId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Method = table.Column<int>(type: "int", nullable: false),
                    ByUserId = table.Column<long>(type: "bigint", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExamCredentials",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RegistrationId = table.Column<long>(type: "bigint", nullable: false),
                    SecretHmac = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    SecretEnc = table.Column<byte[]>(type: "varbinary(128)", maxLength: 128, nullable: true),
                    KeyVersion = table.Column<int>(type: "int", nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamCredentials", x => x.Id);
                    table.UniqueConstraint("AK_ExamCredentials_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "OutboundMessages",
                schema: "ntf",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    TemplateCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboundMessages", x => x.Id);
                    table.UniqueConstraint("AK_OutboundMessages_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "QrTokens",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdmitCardId = table.Column<long>(type: "bigint", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrTokens_AdmitCards_AdmitCardId",
                        column: x => x.AdmitCardId,
                        principalSchema: "reg",
                        principalTable: "AdmitCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdmitCards_RegistrationId_Version",
                schema: "reg",
                table: "AdmitCards",
                columns: new[] { "RegistrationId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_ExamVenueId_Status",
                schema: "reg",
                table: "Attendance",
                columns: new[] { "ExamVenueId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceEvents_RegistrationId",
                schema: "reg",
                table: "AttendanceEvents",
                column: "RegistrationId");

            migrationBuilder.CreateIndex(
                name: "UX_Credential_ActivePerRegistration",
                schema: "reg",
                table: "ExamCredentials",
                column: "RegistrationId",
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Outbound_Pending",
                schema: "ntf",
                table: "OutboundMessages",
                column: "Id",
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_QrTokens_AdmitCardId",
                schema: "reg",
                table: "QrTokens",
                column: "AdmitCardId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QrTokens_TokenHash",
                schema: "reg",
                table: "QrTokens",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Attendance",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "AttendanceEvents",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "ExamCredentials",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "OutboundMessages",
                schema: "ntf");

            migrationBuilder.DropTable(
                name: "QrTokens",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "AdmitCards",
                schema: "reg");
        }
    }
}
