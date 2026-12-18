using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PUPaperTracker.Migrations;

/// <inheritdoc />
public partial class _20261218145807_AlignCurrentModel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ArchivePaperId",
            table: "SimilarityMatches",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsRepository",
            table: "SimilarityMatches",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "ArchivedAt",
            table: "Proposals",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "CommentsResolved",
            table: "Proposals",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "CountsTowardLimit",
            table: "Proposals",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "CourseCode",
            table: "Proposals",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Proposals",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "CourseCode",
            table: "ArchivePapers",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GroupSignature",
            table: "ArchivePapers",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SubmittedById",
            table: "ArchivePapers",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Courses",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                FacultyId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Courses", x => x.Id);
                table.ForeignKey(
                    name: "FK_Courses_Users_FacultyId",
                    column: x => x.FacultyId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProposalReviews",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ProposalId = table.Column<int>(type: "int", nullable: false),
                AdviserId = table.Column<int>(type: "int", nullable: false),
                Decision = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Finding = table.Column<string>(type: "nvarchar(max)", nullable: true),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProposalReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProposalReviews_Proposals_ProposalId",
                    column: x => x.ProposalId,
                    principalTable: "Proposals",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProposalReviews_Users_AdviserId",
                    column: x => x.AdviserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProposalVersions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ProposalId = table.Column<int>(type: "int", nullable: false),
                VersionNumber = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Abstract = table.Column<string>(type: "nvarchar(max)", nullable: true),
                FileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                FacultyComment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ExaminationFinding = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ArchivedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProposalVersions", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProposalVersions_Proposals_ProposalId",
                    column: x => x.ProposalId,
                    principalTable: "Proposals",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Courses_Code",
            table: "Courses",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Courses_FacultyId",
            table: "Courses",
            column: "FacultyId");

        migrationBuilder.CreateIndex(
            name: "IX_ProposalReviews_AdviserId",
            table: "ProposalReviews",
            column: "AdviserId");

        migrationBuilder.CreateIndex(
            name: "IX_ProposalReviews_ProposalId",
            table: "ProposalReviews",
            column: "ProposalId");

        migrationBuilder.CreateIndex(
            name: "IX_ProposalVersions_ProposalId",
            table: "ProposalVersions",
            column: "ProposalId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Courses");

        migrationBuilder.DropTable(
            name: "ProposalReviews");

        migrationBuilder.DropTable(
            name: "ProposalVersions");

        migrationBuilder.DropColumn(
            name: "ArchivePaperId",
            table: "SimilarityMatches");

        migrationBuilder.DropColumn(
            name: "IsRepository",
            table: "SimilarityMatches");

        migrationBuilder.DropColumn(
            name: "ArchivedAt",
            table: "Proposals");

        migrationBuilder.DropColumn(
            name: "CommentsResolved",
            table: "Proposals");

        migrationBuilder.DropColumn(
            name: "CountsTowardLimit",
            table: "Proposals");

        migrationBuilder.DropColumn(
            name: "CourseCode",
            table: "Proposals");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "Proposals");

        migrationBuilder.DropColumn(
            name: "CourseCode",
            table: "ArchivePapers");

        migrationBuilder.DropColumn(
            name: "GroupSignature",
            table: "ArchivePapers");

        migrationBuilder.DropColumn(
            name: "SubmittedById",
            table: "ArchivePapers");
    }
}
