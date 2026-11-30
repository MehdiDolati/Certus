using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Certus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AgentAssistedResearchIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResearchConversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OutcomeRationale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InitialRawInput = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchConversations_ResearchQuestions_SourceQuestionId",
                        column: x => x.SourceQuestionId,
                        principalTable: "ResearchQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuestionObservationArtifacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArtifactName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StorageLocation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RawInput = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CoreObservationQuestion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Context = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AssumptionsInterpretations = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Unknowns = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PrimaryResearchQuestion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OpenClarifications = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionObservationArtifacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuestionObservationArtifacts_ResearchConversations_SourceConversationId",
                        column: x => x.SourceConversationId,
                        principalTable: "ResearchConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuestionObservationArtifacts_ResearchQuestions_SourceQuestionId",
                        column: x => x.SourceQuestionId,
                        principalTable: "ResearchQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResearchConversationMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchConversationMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchConversationMessages_ResearchConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "ResearchConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResearchSharedContextReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OriginalUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StorageKey = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MediaType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExtractionStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchSharedContextReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchSharedContextReferences_ResearchConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "ResearchConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResearchFormulationEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Claim = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Provenance = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchFormulationEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchFormulationEvidence_QuestionObservationArtifacts_ArtifactId",
                        column: x => x.ArtifactId,
                        principalTable: "QuestionObservationArtifacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResearchRelatedQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionText = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchRelatedQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchRelatedQuestions_QuestionObservationArtifacts_ArtifactId",
                        column: x => x.ArtifactId,
                        principalTable: "QuestionObservationArtifacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResearchConversationProposals",
                columns: table => new
                {
                    ProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Readiness = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BlockingClarification = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ApprovedArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchConversationProposals", x => new { x.ConversationId, x.ProposalId });
                    table.ForeignKey(
                        name: "FK_ResearchConversationProposals_QuestionObservationArtifacts_ApprovedArtifactId",
                        column: x => x.ApprovedArtifactId,
                        principalTable: "QuestionObservationArtifacts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ResearchConversationProposals_ResearchConversationMessages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "ResearchConversationMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ResearchConversationProposals_ResearchConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "ResearchConversations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionObservationArtifacts_SourceConversationId_ProposalId",
                table: "QuestionObservationArtifacts",
                columns: new[] { "SourceConversationId", "ProposalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionObservationArtifacts_SourceQuestionId",
                table: "QuestionObservationArtifacts",
                column: "SourceQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchConversationMessages_ConversationId_Sequence",
                table: "ResearchConversationMessages",
                columns: new[] { "ConversationId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResearchConversationProposals_ApprovedArtifactId",
                table: "ResearchConversationProposals",
                column: "ApprovedArtifactId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchConversationProposals_MessageId",
                table: "ResearchConversationProposals",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchConversations_SourceQuestionId",
                table: "ResearchConversations",
                column: "SourceQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchFormulationEvidence_ArtifactId",
                table: "ResearchFormulationEvidence",
                column: "ArtifactId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchRelatedQuestions_ArtifactId",
                table: "ResearchRelatedQuestions",
                column: "ArtifactId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchSharedContextReferences_ConversationId_CreatedAt",
                table: "ResearchSharedContextReferences",
                columns: new[] { "ConversationId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResearchConversationProposals");

            migrationBuilder.DropTable(
                name: "ResearchFormulationEvidence");

            migrationBuilder.DropTable(
                name: "ResearchRelatedQuestions");

            migrationBuilder.DropTable(
                name: "ResearchSharedContextReferences");

            migrationBuilder.DropTable(
                name: "ResearchConversationMessages");

            migrationBuilder.DropTable(
                name: "QuestionObservationArtifacts");

            migrationBuilder.DropTable(
                name: "ResearchConversations");
        }
    }
}
