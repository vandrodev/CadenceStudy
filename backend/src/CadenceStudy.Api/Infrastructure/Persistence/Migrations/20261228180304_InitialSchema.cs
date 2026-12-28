using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadenceStudy.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudyPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    SubjectPrompt = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    TargetDeadline = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    DailyReviewCap = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 10),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OidcIssuer = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    OidcSubject = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                    EmailVerified = table.Column<bool>(type: "INTEGER", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Role = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, defaultValue: "Learner"),
                    IsBlocked = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    BlockedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    BlockedReason = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    SessionVersion = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    CustomDailyTokenLimit = table.Column<int>(type: "INTEGER", nullable: true),
                    CustomDailyAiRequestLimit = table.Column<int>(type: "INTEGER", nullable: true),
                    CustomMaxConcurrentAiCalls = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastLoginAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudyConcepts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyPlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedMinutes = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 15),
                    MasteryProbability = table.Column<double>(type: "REAL", nullable: false, defaultValue: 0.5),
                    IsMastered = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    MasteredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    Repetitions = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    IntervalDays = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    EaseFactor = table.Column<double>(type: "REAL", nullable: false, defaultValue: 2.5),
                    NextReviewDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    LastReviewedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyConcepts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudyConcepts_StudyPlans_StudyPlanId",
                        column: x => x.StudyPlanId,
                        principalTable: "StudyPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudyTopics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyPlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    Repetitions = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    IntervalDays = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    EaseFactor = table.Column<double>(type: "REAL", nullable: false, defaultValue: 2.5),
                    NextReviewDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    LastReviewedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyTopics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudyTopics_StudyPlans_StudyPlanId",
                        column: x => x.StudyPlanId,
                        principalTable: "StudyPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Action = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    TargetType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    TargetId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    DetailsJson = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminAuditLogs_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "AiUsageLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Operation = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Model = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    InputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    OutputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    UtcDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiUsageLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "BetaInvites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    InvitedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AcceptedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BetaInvites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BetaInvites_Users_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BetaInvites_Users_InvitedByUserId",
                        column: x => x.InvitedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    IsAiGenerationPaused = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    AiPauseReason = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    GlobalDailySpendCapUsd = table.Column<decimal>(type: "TEXT", nullable: false, defaultValue: 5.00m),
                    DefaultUserDailyTokenLimit = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 50000),
                    DefaultUserDailyAiRequestLimit = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 40),
                    DefaultUserMaxConcurrentAiCalls = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    GlobalMaxConcurrentAiCalls = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 10),
                    IpRequestsPerMinuteLimit = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 60),
                    UserRequestsPerMinuteLimit = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 30),
                    UserQuizAttemptsPerMinuteLimit = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 20),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SystemSettings_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ConceptLessons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    Explanation = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Example = table.Column<string>(type: "TEXT", maxLength: 2500, nullable: false),
                    CommonMistakes = table.Column<string>(type: "TEXT", nullable: false),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ModelUsed = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptLessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptLessons_StudyConcepts_StudyConceptId",
                        column: x => x.StudyConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConceptPrerequisites",
                columns: table => new
                {
                    ConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PrerequisiteConceptId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptPrerequisites", x => new { x.ConceptId, x.PrerequisiteConceptId });
                    table.ForeignKey(
                        name: "FK_ConceptPrerequisites_StudyConcepts_ConceptId",
                        column: x => x.ConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConceptPrerequisites_StudyConcepts_PrerequisiteConceptId",
                        column: x => x.PrerequisiteConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReviewLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyTopicId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QualityScore = table.Column<int>(type: "INTEGER", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    PreviousIntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    NewIntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEaseFactor = table.Column<double>(type: "REAL", nullable: false),
                    NewEaseFactor = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewLogs_StudyTopics_StudyTopicId",
                        column: x => x.StudyTopicId,
                        principalTable: "StudyTopics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConceptLessonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LessonVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    QuestionText = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    QuestionHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Options = table.Column<string>(type: "TEXT", nullable: false),
                    CorrectOptionIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    Explanation = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    RelatedSection = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    RelatedExcerpt = table.Column<string>(type: "TEXT", maxLength: 600, nullable: false),
                    IsContested = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizQuestions_ConceptLessons_ConceptLessonId",
                        column: x => x.ConceptLessonId,
                        principalTable: "ConceptLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizQuestions_StudyConcepts_StudyConceptId",
                        column: x => x.StudyConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConceptLessonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LessonVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, defaultValue: "InProgress"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizSessions_ConceptLessons_ConceptLessonId",
                        column: x => x.ConceptLessonId,
                        principalTable: "ConceptLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizSessions_StudyConcepts_StudyConceptId",
                        column: x => x.StudyConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizSessions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizQuestionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuestionHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SelectedOptionIndex = table.Column<int>(type: "INTEGER", nullable: true),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ContestedReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    PreviousMastery = table.Column<double>(type: "REAL", nullable: false),
                    NewMastery = table.Column<double>(type: "REAL", nullable: false),
                    AttemptDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    AttemptedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizAttempts_QuizQuestions_QuizQuestionId",
                        column: x => x.QuizQuestionId,
                        principalTable: "QuizQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizAttempts_QuizSessions_QuizSessionId",
                        column: x => x.QuizSessionId,
                        principalTable: "QuizSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizAttempts_StudyConcepts_StudyConceptId",
                        column: x => x.StudyConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizAttempts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizSessionQuestions",
                columns: table => new
                {
                    QuizSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizQuestionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizSessionQuestions", x => new { x.QuizSessionId, x.QuizQuestionId });
                    table.ForeignKey(
                        name: "FK_QuizSessionQuestions_QuizQuestions_QuizQuestionId",
                        column: x => x.QuizQuestionId,
                        principalTable: "QuizQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizSessionQuestions_QuizSessions_QuizSessionId",
                        column: x => x.QuizSessionId,
                        principalTable: "QuizSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "SystemSettings",
                columns: new[] { "Id", "AiPauseReason", "DefaultUserDailyAiRequestLimit", "DefaultUserDailyTokenLimit", "DefaultUserMaxConcurrentAiCalls", "GlobalDailySpendCapUsd", "GlobalMaxConcurrentAiCalls", "IpRequestsPerMinuteLimit", "UpdatedAt", "UpdatedByUserId", "UserQuizAttemptsPerMinuteLimit", "UserRequestsPerMinuteLimit" },
                values: new object[] { 1, null, 40, 50000, 1, 5.00m, 10, 60, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, 30 });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_AdminUserId",
                table: "AdminAuditLogs",
                column: "AdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_CreatedAt",
                table: "AdminAuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageLogs_UserId_UtcDate_Status",
                table: "AiUsageLogs",
                columns: new[] { "UserId", "UtcDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageLogs_UtcDate_Status",
                table: "AiUsageLogs",
                columns: new[] { "UtcDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BetaInvites_AcceptedByUserId",
                table: "BetaInvites",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BetaInvites_InvitedByUserId",
                table: "BetaInvites",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BetaInvites_NormalizedEmail",
                table: "BetaInvites",
                column: "NormalizedEmail",
                unique: true,
                filter: "[Status] IN ('Pending', 'Accepted')");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessons_StudyConceptId",
                table: "ConceptLessons",
                column: "StudyConceptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConceptPrerequisites_PrerequisiteConceptId",
                table: "ConceptPrerequisites",
                column: "PrerequisiteConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_QuizQuestionId",
                table: "QuizAttempts",
                column: "QuizQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_QuizSessionId_QuizQuestionId",
                table: "QuizAttempts",
                columns: new[] { "QuizSessionId", "QuizQuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_StudyConceptId_Outcome_AttemptDate",
                table: "QuizAttempts",
                columns: new[] { "StudyConceptId", "Outcome", "AttemptDate" });

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_UserId",
                table: "QuizAttempts",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_ConceptLessonId",
                table: "QuizQuestions",
                column: "ConceptLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_QuestionHash",
                table: "QuizQuestions",
                column: "QuestionHash");

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_StudyConceptId_LessonVersion",
                table: "QuizQuestions",
                columns: new[] { "StudyConceptId", "LessonVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_QuizSessionQuestions_QuizQuestionId",
                table: "QuizSessionQuestions",
                column: "QuizQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizSessions_ConceptLessonId",
                table: "QuizSessions",
                column: "ConceptLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizSessions_StudyConceptId",
                table: "QuizSessions",
                column: "StudyConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizSessions_UserId_StudyConceptId_Status",
                table: "QuizSessions",
                columns: new[] { "UserId", "StudyConceptId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewLogs_StudyTopicId",
                table: "ReviewLogs",
                column: "StudyTopicId");

            migrationBuilder.CreateIndex(
                name: "IX_StudyConcepts_NextReviewDate",
                table: "StudyConcepts",
                column: "NextReviewDate");

            migrationBuilder.CreateIndex(
                name: "IX_StudyConcepts_StudyPlanId",
                table: "StudyConcepts",
                column: "StudyPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_StudyTopics_NextReviewDate",
                table: "StudyTopics",
                column: "NextReviewDate");

            migrationBuilder.CreateIndex(
                name: "IX_StudyTopics_StudyPlanId",
                table: "StudyTopics",
                column: "StudyPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettings_UpdatedByUserId",
                table: "SystemSettings",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Users_OidcIssuer_OidcSubject",
                table: "Users",
                columns: new[] { "OidcIssuer", "OidcSubject" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminAuditLogs");

            migrationBuilder.DropTable(
                name: "AiUsageLogs");

            migrationBuilder.DropTable(
                name: "BetaInvites");

            migrationBuilder.DropTable(
                name: "ConceptPrerequisites");

            migrationBuilder.DropTable(
                name: "QuizAttempts");

            migrationBuilder.DropTable(
                name: "QuizSessionQuestions");

            migrationBuilder.DropTable(
                name: "ReviewLogs");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropTable(
                name: "QuizQuestions");

            migrationBuilder.DropTable(
                name: "QuizSessions");

            migrationBuilder.DropTable(
                name: "StudyTopics");

            migrationBuilder.DropTable(
                name: "ConceptLessons");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "StudyConcepts");

            migrationBuilder.DropTable(
                name: "StudyPlans");
        }
    }
}
