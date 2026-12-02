using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iExam.Hosts.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class Phase3Enrollment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reg");

            migrationBuilder.EnsureSchema(
                name: "acad");

            migrationBuilder.CreateTable(
                name: "AcademicMasterRecords",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<long>(type: "bigint", nullable: false),
                    InstitutionId = table.Column<long>(type: "bigint", nullable: false),
                    MatricExamDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MatricRollNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    MatricBoardName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    MatricPassingYear = table.Column<int>(type: "int", nullable: true),
                    MatricTotalMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    MatricObtainedMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    MatricGrade = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    VerificationStatus = table.Column<int>(type: "int", nullable: false),
                    VerifiedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicMasterRecords", x => x.Id);
                    table.UniqueConstraint("AK_AcademicMasterRecords_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "CourseEnrollments",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<long>(type: "bigint", nullable: false),
                    InstitutionId = table.Column<long>(type: "bigint", nullable: false),
                    CampusId = table.Column<long>(type: "bigint", nullable: false),
                    CourseVersionId = table.Column<long>(type: "bigint", nullable: false),
                    EnrollmentNo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EnrollmentDate = table.Column<DateOnly>(type: "date", nullable: false),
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
                    table.PrimaryKey("PK_CourseEnrollments", x => x.Id);
                    table.UniqueConstraint("AK_CourseEnrollments_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "Courses",
                schema: "acad",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    QualificationType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Courses", x => x.Id);
                    table.UniqueConstraint("AK_Courses_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentVerifications",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnrollmentId = table.Column<long>(type: "bigint", nullable: false),
                    VerifiedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DiscrepancyNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Approved = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentVerifications", x => x.Id);
                    table.UniqueConstraint("AK_DocumentVerifications_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "EligibilityEvaluations",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExaminationId = table.Column<long>(type: "bigint", nullable: false),
                    StudentId = table.Column<long>(type: "bigint", nullable: false),
                    EnrollmentId = table.Column<long>(type: "bigint", nullable: false),
                    InstitutionId = table.Column<long>(type: "bigint", nullable: false),
                    EvaluatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RegistrationDateUsed = table.Column<DateOnly>(type: "date", nullable: false),
                    MatricExamDateUsed = table.Column<DateOnly>(type: "date", nullable: true),
                    MinMonthsRule = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    ConventionVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EarliestPermittedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MatricVerifiedAtEval = table.Column<bool>(type: "bit", nullable: false),
                    DurationRulePassed = table.Column<bool>(type: "bit", nullable: false),
                    PriorPassRulePassed = table.Column<bool>(type: "bit", nullable: false),
                    Eligible = table.Column<bool>(type: "bit", nullable: false),
                    ReasonsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EligibilityEvaluations", x => x.Id);
                    table.UniqueConstraint("AK_EligibilityEvaluations_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "FileObjects",
                schema: "cfg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Container = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileObjects", x => x.Id);
                    table.UniqueConstraint("AK_FileObjects_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "Students",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<long>(type: "bigint", nullable: false),
                    CampusId = table.Column<long>(type: "bigint", nullable: false),
                    StudentNo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FatherName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MotherName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                    Gender = table.Column<int>(type: "int", nullable: true),
                    NationalIdHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: true),
                    NationalIdEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Mobile = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PhotoFileId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Students", x => x.Id);
                    table.UniqueConstraint("AK_Students_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "Subjects",
                schema: "acad",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MaxMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    PassingMarks = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    DefaultDifficulty = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Subjects", x => x.Id);
                    table.UniqueConstraint("AK_Subjects_PublicId", x => x.PublicId);
                });

            migrationBuilder.CreateTable(
                name: "EnrollmentDocuments",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnrollmentId = table.Column<long>(type: "bigint", nullable: false),
                    DocType = table.Column<int>(type: "int", nullable: false),
                    FileObjectId = table.Column<long>(type: "bigint", nullable: false),
                    OcrStatus = table.Column<int>(type: "int", nullable: false),
                    ArchiveStatus = table.Column<int>(type: "int", nullable: false),
                    UploadedBy = table.Column<long>(type: "bigint", nullable: true),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnrollmentDocuments", x => x.Id);
                    table.UniqueConstraint("AK_EnrollmentDocuments_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_EnrollmentDocuments_CourseEnrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalSchema: "reg",
                        principalTable: "CourseEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CourseVersions",
                schema: "acad",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<long>(type: "bigint", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    SemesterCount = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_CourseVersions", x => x.Id);
                    table.UniqueConstraint("AK_CourseVersions_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_CourseVersions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalSchema: "acad",
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DocumentExtractions",
                schema: "reg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocumentId = table.Column<long>(type: "bigint", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    FieldsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: false),
                    RawText = table.Column<string>(type: "nvarchar(max)", maxLength: 512, nullable: true),
                    MinConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    ExtractedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentExtractions", x => x.Id);
                    table.UniqueConstraint("AK_DocumentExtractions_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_DocumentExtractions_EnrollmentDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "reg",
                        principalTable: "EnrollmentDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Semesters",
                schema: "acad",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PassingPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Semesters", x => x.Id);
                    table.UniqueConstraint("AK_Semesters_PublicId", x => x.PublicId);
                    table.ForeignKey(
                        name: "FK_Semesters_CourseVersions_CourseVersionId",
                        column: x => x.CourseVersionId,
                        principalSchema: "acad",
                        principalTable: "CourseVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemesterSubjects",
                schema: "acad",
                columns: table => new
                {
                    SemesterId = table.Column<long>(type: "bigint", nullable: false),
                    SubjectId = table.Column<long>(type: "bigint", nullable: false),
                    Weightage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    IsExamEligible = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemesterSubjects", x => new { x.SemesterId, x.SubjectId });
                    table.ForeignKey(
                        name: "FK_SemesterSubjects_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalSchema: "acad",
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SemesterSubjects_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalSchema: "acad",
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcademicMasterRecords_StudentId",
                schema: "reg",
                table: "AcademicMasterRecords",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_EnrollmentNo",
                schema: "reg",
                table: "CourseEnrollments",
                column: "EnrollmentNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_InstitutionId_CampusId_Status",
                schema: "reg",
                table: "CourseEnrollments",
                columns: new[] { "InstitutionId", "CampusId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Enrollment_ActivePerCourse",
                schema: "reg",
                table: "CourseEnrollments",
                columns: new[] { "StudentId", "CourseVersionId" },
                unique: true,
                filter: "[Status] < 8");

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Code",
                schema: "acad",
                table: "Courses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseVersions_CourseId_VersionNo",
                schema: "acad",
                table: "CourseVersions",
                columns: new[] { "CourseId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentExtractions_DocumentId",
                schema: "reg",
                table: "DocumentExtractions",
                column: "DocumentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentVerifications_EnrollmentId",
                schema: "reg",
                table: "DocumentVerifications",
                column: "EnrollmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EligibilityEvaluations_ExaminationId_StudentId",
                schema: "reg",
                table: "EligibilityEvaluations",
                columns: new[] { "ExaminationId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_EligibilityEvaluations_InstitutionId_ExaminationId_Eligible",
                schema: "reg",
                table: "EligibilityEvaluations",
                columns: new[] { "InstitutionId", "ExaminationId", "Eligible" });

            migrationBuilder.CreateIndex(
                name: "IX_EnrollmentDocuments_EnrollmentId_DocType",
                schema: "reg",
                table: "EnrollmentDocuments",
                columns: new[] { "EnrollmentId", "DocType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FileObjects_Container_StorageKey",
                schema: "cfg",
                table: "FileObjects",
                columns: new[] { "Container", "StorageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_CourseVersionId_Number",
                schema: "acad",
                table: "Semesters",
                columns: new[] { "CourseVersionId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SemesterSubjects_SubjectId",
                schema: "acad",
                table: "SemesterSubjects",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_InstitutionId_CampusId_Status",
                schema: "reg",
                table: "Students",
                columns: new[] { "InstitutionId", "CampusId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Students_NationalIdHash",
                schema: "reg",
                table: "Students",
                column: "NationalIdHash",
                unique: true,
                filter: "[NationalIdHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentNo",
                schema: "reg",
                table: "Students",
                column: "StudentNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_Code",
                schema: "acad",
                table: "Subjects",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcademicMasterRecords",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "DocumentExtractions",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "DocumentVerifications",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "EligibilityEvaluations",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "FileObjects",
                schema: "cfg");

            migrationBuilder.DropTable(
                name: "SemesterSubjects",
                schema: "acad");

            migrationBuilder.DropTable(
                name: "Students",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "EnrollmentDocuments",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "Semesters",
                schema: "acad");

            migrationBuilder.DropTable(
                name: "Subjects",
                schema: "acad");

            migrationBuilder.DropTable(
                name: "CourseEnrollments",
                schema: "reg");

            migrationBuilder.DropTable(
                name: "CourseVersions",
                schema: "acad");

            migrationBuilder.DropTable(
                name: "Courses",
                schema: "acad");
        }
    }
}
