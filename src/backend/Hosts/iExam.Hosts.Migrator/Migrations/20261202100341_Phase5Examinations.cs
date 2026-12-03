using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iExam.Hosts.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class Phase5Examinations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "exam");

            migrationBuilder.CreateTable(
                name: "Examinations",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RegistrationOpensUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RegistrationClosesUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    WindowOpensUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    WindowClosesUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RequireAttendance = table.Column<bool>(type: "bit", nullable: false),
                    ResultReleasePolicy = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    DurationRuleApplies = table.Column<bool>(type: "bit", nullable: false),
                    MinMonthsRule = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    ConventionVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Examinations", x => x.Id);
                    table.UniqueConstraint("AK_Examinations_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "ExamPapers",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ExamType = table.Column<int>(type: "int", nullable: false),
                    CourseVersionId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamPapers", x => x.Id);
                    table.UniqueConstraint("AK_ExamPapers_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "ExamRegistrations",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExaminationId = table.Column<long>(type: "bigint", nullable: false),
                    StudentId = table.Column<long>(type: "bigint", nullable: false),
                    CourseEnrollmentId = table.Column<long>(type: "bigint", nullable: false),
                    EligibilityEvaluationId = table.Column<long>(type: "bigint", nullable: false),
                    InstitutionId = table.Column<long>(type: "bigint", nullable: false),
                    CampusId = table.Column<long>(type: "bigint", nullable: false),
                    AttemptNo = table.Column<int>(type: "int", nullable: false),
                    SittingId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<long>(type: "bigint", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamRegistrations", x => x.Id);
                    table.UniqueConstraint("AK_ExamRegistrations_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "PaperSnapshots",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    FrozenAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SnapshotHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    PoolSize = table.Column<int>(type: "int", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperSnapshots", x => x.Id);
                    table.UniqueConstraint("AK_PaperSnapshots_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "ExaminationSemesters",
                schema: "exam",
                columns: table => new
                {
                    ExaminationId = table.Column<long>(type: "bigint", nullable: false),
                    SemesterId = table.Column<long>(type: "bigint", nullable: false),
                    SemesterNumber = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExaminationSemesters", x => new { x.ExaminationId, x.SemesterId });
                    table.ForeignKey(
                        name: "FK_ExaminationSemesters_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalSchema: "exam",
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sittings",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExaminationId = table.Column<long>(type: "bigint", nullable: false),
                    ExamVenueId = table.Column<long>(type: "bigint", nullable: false),
                    StartsUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: true),
                    SetByUserId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sittings", x => x.Id);
                    table.UniqueConstraint("AK_Sittings_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_Sittings_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalSchema: "exam",
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExamPaperVersions",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExamPaperId = table.Column<long>(type: "bigint", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PaperMode = table.Column<int>(type: "int", nullable: false),
                    TotalQuestions = table.Column<int>(type: "int", nullable: false),
                    TotalMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    PassingPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ComprehensivePassPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    MultiAnswerPolicy = table.Column<int>(type: "int", nullable: false),
                    NegativeMarking = table.Column<bool>(type: "bit", nullable: false),
                    OrderingMode = table.Column<int>(type: "int", nullable: false),
                    ShuffleOptions = table.Column<bool>(type: "bit", nullable: false),
                    AllowBackNavigation = table.Column<bool>(type: "bit", nullable: false),
                    SetterUserId = table.Column<long>(type: "bigint", nullable: true),
                    CheckerUserId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamPaperVersions", x => x.Id);
                    table.UniqueConstraint("AK_ExamPaperVersions_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_ExamPaperVersions_ExamPapers_ExamPaperId",
                        column: x => x.ExamPaperId,
                        principalSchema: "exam",
                        principalTable: "ExamPapers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SnapshotQuestions",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SnapshotId = table.Column<long>(type: "bigint", nullable: false),
                    QuestionVersionId = table.Column<long>(type: "bigint", nullable: false),
                    RuleId = table.Column<long>(type: "bigint", nullable: true),
                    SubjectId = table.Column<long>(type: "bigint", nullable: false),
                    Difficulty = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: false),
                    Marks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    NegativeMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    LockOptionOrder = table.Column<bool>(type: "bit", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnapshotQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SnapshotQuestions_PaperSnapshots_SnapshotId",
                        column: x => x.SnapshotId,
                        principalSchema: "exam",
                        principalTable: "PaperSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaperApprovals",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    ByUserId = table.Column<long>(type: "bigint", nullable: true),
                    Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaperApprovals_ExamPaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalSchema: "exam",
                        principalTable: "ExamPaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaperRules",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    SubjectId = table.Column<long>(type: "bigint", nullable: false),
                    Difficulty = table.Column<int>(type: "int", nullable: false),
                    TopicId = table.Column<long>(type: "bigint", nullable: true),
                    QuestionCount = table.Column<int>(type: "int", nullable: false),
                    MarksPerQuestion = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    NegativeMarksPerQuestion = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaperRules_ExamPaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalSchema: "exam",
                        principalTable: "ExamPaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaperSemesters",
                schema: "exam",
                columns: table => new
                {
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    SemesterId = table.Column<long>(type: "bigint", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperSemesters", x => new { x.PaperVersionId, x.SemesterId });
                    table.ForeignKey(
                        name: "FK_PaperSemesters_ExamPaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalSchema: "exam",
                        principalTable: "ExamPaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaperSubjects",
                schema: "exam",
                columns: table => new
                {
                    PaperVersionId = table.Column<long>(type: "bigint", nullable: false),
                    SubjectId = table.Column<long>(type: "bigint", nullable: false),
                    QuestionPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MarksPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MinPassPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperSubjects", x => new { x.PaperVersionId, x.SubjectId });
                    table.ForeignKey(
                        name: "FK_PaperSubjects_ExamPaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalSchema: "exam",
                        principalTable: "ExamPaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SnapshotOptions",
                schema: "exam",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SnapshotQuestionId = table.Column<long>(type: "bigint", nullable: false),
                    CanonicalIndex = table.Column<byte>(type: "tinyint", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: false),
                    IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnapshotOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SnapshotOptions_SnapshotQuestions_SnapshotQuestionId",
                        column: x => x.SnapshotQuestionId,
                        principalSchema: "exam",
                        principalTable: "SnapshotQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Examinations_Code",
                schema: "exam",
                table: "Examinations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamPapers_Code",
                schema: "exam",
                table: "ExamPapers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamPaperVersions_ExamPaperId_VersionNo",
                schema: "exam",
                table: "ExamPaperVersions",
                columns: new[] { "ExamPaperId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamRegistrations_ExaminationId_StudentId_AttemptNo",
                schema: "reg",
                table: "ExamRegistrations",
                columns: new[] { "ExaminationId", "StudentId", "AttemptNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamRegistrations_InstitutionId_ExaminationId_Status",
                schema: "reg",
                table: "ExamRegistrations",
                columns: new[] { "InstitutionId", "ExaminationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ExamRegistration_Active",
                schema: "reg",
                table: "ExamRegistrations",
                columns: new[] { "ExaminationId", "StudentId" },
                unique: true,
                filter: "[Status] < 2");

            migrationBuilder.CreateIndex(
                name: "IX_PaperApprovals_PaperVersionId",
                schema: "exam",
                table: "PaperApprovals",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaperRules_PaperVersionId_SubjectId_Difficulty_TopicId",
                schema: "exam",
                table: "PaperRules",
                columns: new[] { "PaperVersionId", "SubjectId", "Difficulty", "TopicId" },
                unique: true,
                filter: "[TopicId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaperSnapshots_PaperVersionId",
                schema: "exam",
                table: "PaperSnapshots",
                column: "PaperVersionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sittings_ExaminationId_ExamVenueId",
                schema: "exam",
                table: "Sittings",
                columns: new[] { "ExaminationId", "ExamVenueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotOptions_SnapshotQuestionId",
                schema: "exam",
                table: "SnapshotOptions",
                column: "SnapshotQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotQuestions_SnapshotId_SubjectId_Difficulty",
                schema: "exam",
                table: "SnapshotQuestions",
                columns: new[] { "SnapshotId", "SubjectId", "Difficulty" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExaminationSemesters",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "ExamRegistrations",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "PaperApprovals",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "PaperRules",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "PaperSemesters",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "PaperSubjects",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "Sittings",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "SnapshotOptions",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "ExamPaperVersions",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "Examinations",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "SnapshotQuestions",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "ExamPapers",
                schema: "exam");

            migrationBuilder.DropTable(
                name: "PaperSnapshots",
                schema: "exam");
        }
    }
}
