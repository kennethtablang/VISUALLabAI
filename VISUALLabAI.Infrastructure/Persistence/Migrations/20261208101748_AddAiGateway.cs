using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VISUALLabAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AiNoticeAcceptedAt",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreferredAiModelId",
                table: "AspNetUsers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiPromptTemplates",
                columns: table => new
                {
                    AiPromptTemplateId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateKey = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SystemPrompt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UserPromptTemplate = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OutputSchemaJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxTokens = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiPromptTemplates", x => x.AiPromptTemplateId);
                });

            migrationBuilder.CreateTable(
                name: "AiProviders",
                columns: table => new
                {
                    AiProviderId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ApiStyle = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BaseUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ApiKeySecretRef = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ResetTimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsLocal = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiProviders", x => x.AiProviderId);
                });

            migrationBuilder.CreateTable(
                name: "AiRequestLogs",
                columns: table => new
                {
                    AiRequestLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserPseudoId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Feature = table.Column<int>(type: "int", nullable: false),
                    TemplateKey = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    TemplateVersion = table.Column<int>(type: "int", nullable: true),
                    TopicKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AiModelId = table.Column<int>(type: "int", nullable: true),
                    ProviderName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ModelKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    WasFallback = table.Column<bool>(type: "bit", nullable: false),
                    PromptTokens = table.Column<int>(type: "int", nullable: false),
                    CompletionTokens = table.Column<int>(type: "int", nullable: false),
                    LatencyMs = table.Column<int>(type: "int", nullable: false),
                    CacheHit = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiRequestLogs", x => x.AiRequestLogId);
                });

            migrationBuilder.CreateTable(
                name: "AiSettings",
                columns: table => new
                {
                    AiSettingsId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoutingMode = table.Column<int>(type: "int", nullable: false),
                    FixedModelId = table.Column<int>(type: "int", nullable: true),
                    ChatModelId = table.Column<int>(type: "int", nullable: true),
                    NarrationModelId = table.Column<int>(type: "int", nullable: true),
                    CommandsModelId = table.Column<int>(type: "int", nullable: true),
                    QuizDraftModelId = table.Column<int>(type: "int", nullable: true),
                    FallbackOnRateLimit = table.Column<bool>(type: "bit", nullable: false),
                    UseCacheFirst = table.Column<bool>(type: "bit", nullable: false),
                    UseLocalWhenOffline = table.Column<bool>(type: "bit", nullable: false),
                    StudentsMayChooseModel = table.Column<bool>(type: "bit", nullable: false),
                    DailyStudentLimit = table.Column<int>(type: "int", nullable: false),
                    MaxQueueWaitSeconds = table.Column<int>(type: "int", nullable: false),
                    QuotaTimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PseudonymSalt = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiSettings", x => x.AiSettingsId);
                });

            migrationBuilder.CreateTable(
                name: "AiUserQuotas",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    QuotaDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RequestsUsed = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUserQuotas", x => new { x.UserId, x.QuotaDate });
                    table.ForeignKey(
                        name: "FK_AiUserQuotas_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AiResponseCache",
                columns: table => new
                {
                    AiResponseCacheId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CacheKey = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    AiPromptTemplateId = table.Column<int>(type: "int", nullable: false),
                    TopicKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ResponseText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ModelKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    HitCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiResponseCache", x => x.AiResponseCacheId);
                    table.ForeignKey(
                        name: "FK_AiResponseCache_AiPromptTemplates_AiPromptTemplateId",
                        column: x => x.AiPromptTemplateId,
                        principalTable: "AiPromptTemplates",
                        principalColumn: "AiPromptTemplateId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiModels",
                columns: table => new
                {
                    AiModelId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AiProviderId = table.Column<int>(type: "int", nullable: false),
                    ModelKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FeatureRoles = table.Column<int>(type: "int", nullable: false),
                    RpmLimit = table.Column<int>(type: "int", nullable: false),
                    RpdLimit = table.Column<int>(type: "int", nullable: true),
                    MaxOutputTokens = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    StudentSelectable = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiModels", x => x.AiModelId);
                    table.ForeignKey(
                        name: "FK_AiModels_AiProviders_AiProviderId",
                        column: x => x.AiProviderId,
                        principalTable: "AiProviders",
                        principalColumn: "AiProviderId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AiFeedback",
                columns: table => new
                {
                    AiFeedbackId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AiResponseCacheId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    IsHelpful = table.Column<bool>(type: "bit", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiFeedback", x => x.AiFeedbackId);
                    table.ForeignKey(
                        name: "FK_AiFeedback_AiResponseCache_AiResponseCacheId",
                        column: x => x.AiResponseCacheId,
                        principalTable: "AiResponseCache",
                        principalColumn: "AiResponseCacheId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiFeedback_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiFeedback_AiResponseCacheId_UserId",
                table: "AiFeedback",
                columns: new[] { "AiResponseCacheId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiFeedback_UserId",
                table: "AiFeedback",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AiModels_AiProviderId_ModelKey",
                table: "AiModels",
                columns: new[] { "AiProviderId", "ModelKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiPromptTemplates_TemplateKey_Version",
                table: "AiPromptTemplates",
                columns: new[] { "TemplateKey", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiRequestLogs_AiModelId_CreatedAt",
                table: "AiRequestLogs",
                columns: new[] { "AiModelId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiRequestLogs_CreatedAt",
                table: "AiRequestLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiResponseCache_AiPromptTemplateId",
                table: "AiResponseCache",
                column: "AiPromptTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_AiResponseCache_CacheKey",
                table: "AiResponseCache",
                column: "CacheKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiFeedback");

            migrationBuilder.DropTable(
                name: "AiModels");

            migrationBuilder.DropTable(
                name: "AiRequestLogs");

            migrationBuilder.DropTable(
                name: "AiSettings");

            migrationBuilder.DropTable(
                name: "AiUserQuotas");

            migrationBuilder.DropTable(
                name: "AiResponseCache");

            migrationBuilder.DropTable(
                name: "AiProviders");

            migrationBuilder.DropTable(
                name: "AiPromptTemplates");

            migrationBuilder.DropColumn(
                name: "AiNoticeAcceptedAt",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PreferredAiModelId",
                table: "AspNetUsers");
        }
    }
}
