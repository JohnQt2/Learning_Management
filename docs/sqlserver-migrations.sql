IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [Username] nvarchar(80) NOT NULL,
        [FullName] nvarchar(max) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [IsLocked] bit NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Courses] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(40) NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [JoinCode] nvarchar(12) NOT NULL,
        [LecturerId] int NOT NULL,
        CONSTRAINT [PK_Courses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Courses_Users_LecturerId] FOREIGN KEY ([LecturerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Enrollments] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [StudentId] int NOT NULL,
        [EnrolledAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Enrollments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Enrollments_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Enrollments_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Quizzes] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [PublishedAt] datetime2 NULL,
        CONSTRAINT [PK_Quizzes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Quizzes_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Topics] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Topics] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Topics_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [QuizAttempts] (
        [Id] int NOT NULL IDENTITY,
        [QuizId] int NOT NULL,
        [StudentId] int NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Score] decimal(5,2) NOT NULL,
        [SubmittedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_QuizAttempts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QuizAttempts_Quizzes_QuizId] FOREIGN KEY ([QuizId]) REFERENCES [Quizzes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QuizAttempts_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [LearningMaterials] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [TopicId] int NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [OriginalFileName] nvarchar(max) NOT NULL,
        [StoragePath] nvarchar(max) NOT NULL,
        [ExtractedText] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LearningMaterials] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LearningMaterials_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LearningMaterials_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [AIGenerationLogs] (
        [Id] int NOT NULL IDENTITY,
        [MaterialId] int NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [ErrorMessage] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AIGenerationLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AIGenerationLogs_LearningMaterials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [LearningMaterials] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [MaterialRecommendations] (
        [Id] int NOT NULL IDENTITY,
        [AttemptId] int NOT NULL,
        [MaterialId] int NOT NULL,
        [TopicId] int NOT NULL,
        CONSTRAINT [PK_MaterialRecommendations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MaterialRecommendations_LearningMaterials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [LearningMaterials] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialRecommendations_QuizAttempts_AttemptId] FOREIGN KEY ([AttemptId]) REFERENCES [QuizAttempts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [Questions] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [TopicId] int NOT NULL,
        [MaterialId] int NULL,
        [Content] nvarchar(max) NOT NULL,
        [Explanation] nvarchar(max) NOT NULL,
        [Source] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_Questions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Questions_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Questions_LearningMaterials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [LearningMaterials] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Questions_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [AnswerOptions] (
        [Id] int NOT NULL IDENTITY,
        [QuestionId] int NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [IsCorrect] bit NOT NULL,
        CONSTRAINT [PK_AnswerOptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerOptions_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [QuizQuestions] (
        [QuizId] int NOT NULL,
        [QuestionId] int NOT NULL,
        CONSTRAINT [PK_QuizQuestions] PRIMARY KEY ([QuizId], [QuestionId]),
        CONSTRAINT [FK_QuizQuestions_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QuizQuestions_Quizzes_QuizId] FOREIGN KEY ([QuizId]) REFERENCES [Quizzes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE TABLE [StudentAnswers] (
        [Id] int NOT NULL IDENTITY,
        [AttemptId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [SelectedOptionId] int NOT NULL,
        [IsCorrect] bit NOT NULL,
        CONSTRAINT [PK_StudentAnswers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentAnswers_AnswerOptions_SelectedOptionId] FOREIGN KEY ([SelectedOptionId]) REFERENCES [AnswerOptions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswers_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswers_QuizAttempts_AttemptId] FOREIGN KEY ([AttemptId]) REFERENCES [QuizAttempts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_AIGenerationLogs_MaterialId] ON [AIGenerationLogs] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_AnswerOptions_QuestionId] ON [AnswerOptions] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Courses_Code] ON [Courses] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Courses_JoinCode] ON [Courses] ([JoinCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Courses_LecturerId] ON [Courses] ([LecturerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Enrollments_CourseId_StudentId] ON [Enrollments] ([CourseId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Enrollments_StudentId] ON [Enrollments] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_LearningMaterials_CourseId] ON [LearningMaterials] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_LearningMaterials_TopicId] ON [LearningMaterials] ([TopicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_MaterialRecommendations_AttemptId] ON [MaterialRecommendations] ([AttemptId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_MaterialRecommendations_MaterialId] ON [MaterialRecommendations] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Questions_CourseId] ON [Questions] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Questions_MaterialId] ON [Questions] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Questions_TopicId] ON [Questions] ([TopicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QuizAttempts_QuizId_StudentId] ON [QuizAttempts] ([QuizId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_QuizAttempts_StudentId] ON [QuizAttempts] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_QuizQuestions_QuestionId] ON [QuizQuestions] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Quizzes_CourseId] ON [Quizzes] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_StudentAnswers_AttemptId] ON [StudentAnswers] ([AttemptId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_StudentAnswers_QuestionId] ON [StudentAnswers] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_StudentAnswers_SelectedOptionId] ON [StudentAnswers] ([SelectedOptionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE INDEX [IX_Topics_CourseId] ON [Topics] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Username] ON [Users] ([Username]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130430_InitialBaseline'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023130430_InitialBaseline', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130720_AccountSecurityAndQuizDescription'
)
BEGIN
    ALTER TABLE [Users] ADD [SecurityVersion] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130720_AccountSecurityAndQuizDescription'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [Description] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023130720_AccountSecurityAndQuizDescription'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023130720_AccountSecurityAndQuizDescription', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190002_UserProfileMetadata'
)
BEGIN
    ALTER TABLE [Users] ADD [CreatedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190002_UserProfileMetadata'
)
BEGIN
    ALTER TABLE [Users] ADD [Email] nvarchar(254) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190002_UserProfileMetadata'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261028190002_UserProfileMetadata', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [ContentType] nvarchar(150) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [ExtractionMessage] nvarchar(500) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [ExtractionStatus] nvarchar(30) NOT NULL DEFAULT N'Legacy';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [FileFormat] nvarchar(16) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [SizeBytes] bigint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [UploadedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD [UploadedById] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    CREATE INDEX [IX_LearningMaterials_UploadedById] ON [LearningMaterials] ([UploadedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    ALTER TABLE [LearningMaterials] ADD CONSTRAINT [FK_LearningMaterials_Users_UploadedById] FOREIGN KEY ([UploadedById]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028190321_MaterialExtractionMetadata'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261028190321_MaterialExtractionMetadata', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [Questions] ADD [Difficulty] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [Questions] ADD [SourceChunkIndex] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [Questions] ADD [SourceEndCharacter] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [Questions] ADD [SourceStartCharacter] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [AIGenerationLogs] ADD [ChunkCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [AIGenerationLogs] ADD [DurationMilliseconds] bigint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [AIGenerationLogs] ADD [GeneratedQuestionCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [AIGenerationLogs] ADD [ProviderRequestCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    ALTER TABLE [AIGenerationLogs] ADD [RequestedQuestionCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029053820_AiGenerationProvenance'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261029053820_AiGenerationProvenance', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029054534_QuizRevision'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [Revision] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029054534_QuizRevision'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261029054534_QuizRevision', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    DROP INDEX [IX_QuizAttempts_QuizId_StudentId] ON [QuizAttempts];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [CloseAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [GradingMethod] nvarchar(20) NOT NULL DEFAULT N'Highest';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [MaxAttempts] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [OpenAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [PassGrade] decimal(5,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [ReviewShowAnswers] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [ReviewShowDetails] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [ShuffleOptions] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [ShuffleQuestions] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [TimeLimitMinutes] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [QuizAttempts] ADD [AttemptNo] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [QuizAttempts] ADD [DeadlineAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    ALTER TABLE [QuizAttempts] ADD [StartedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [Announcements] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [AuthorId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [IsPinned] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Announcements] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Announcements_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Announcements_Users_AuthorId] FOREIGN KEY ([AuthorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [Assignments] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [TopicId] int NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [AllowFrom] datetime2 NULL,
        [DueAt] datetime2 NOT NULL,
        [CutoffAt] datetime2 NULL,
        [AllowFile] bit NOT NULL,
        [AllowText] bit NOT NULL,
        [MaxFiles] int NOT NULL,
        [MaxBytes] bigint NOT NULL,
        [MaxGrade] decimal(6,2) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Assignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Assignments_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Assignments_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [CourseResources] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [TopicId] int NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Url] nvarchar(2000) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CourseResources] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseResources_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CourseResources_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [GradeItems] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [SourceType] nvarchar(20) NOT NULL,
        [SourceId] int NOT NULL,
        [Weight] decimal(6,2) NOT NULL,
        CONSTRAINT [PK_GradeItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GradeItems_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [AssignmentSubmissions] (
        [Id] int NOT NULL IDENTITY,
        [AssignmentId] int NOT NULL,
        [StudentId] int NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [SubmittedAt] datetime2 NOT NULL,
        [Grade] decimal(6,2) NULL,
        [Feedback] nvarchar(max) NOT NULL,
        [GradedAt] datetime2 NULL,
        [GradedById] int NULL,
        CONSTRAINT [PK_AssignmentSubmissions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssignmentSubmissions_Assignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [Assignments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssignmentSubmissions_Users_GradedById] FOREIGN KEY ([GradedById]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssignmentSubmissions_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE TABLE [SubmissionFiles] (
        [Id] int NOT NULL IDENTITY,
        [SubmissionId] int NOT NULL,
        [OriginalName] nvarchar(180) NOT NULL,
        [StoredName] nvarchar(64) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [ContentType] nvarchar(150) NOT NULL,
        CONSTRAINT [PK_SubmissionFiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SubmissionFiles_AssignmentSubmissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [AssignmentSubmissions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QuizAttempts_QuizId_StudentId_AttemptNo] ON [QuizAttempts] ([QuizId], [StudentId], [AttemptNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_Announcements_AuthorId] ON [Announcements] ([AuthorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_Announcements_CourseId_CreatedAt] ON [Announcements] ([CourseId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_Assignments_CourseId] ON [Assignments] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_Assignments_TopicId] ON [Assignments] ([TopicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssignmentSubmissions_AssignmentId_StudentId] ON [AssignmentSubmissions] ([AssignmentId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_AssignmentSubmissions_GradedById] ON [AssignmentSubmissions] ([GradedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_AssignmentSubmissions_StudentId] ON [AssignmentSubmissions] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_CourseResources_CourseId] ON [CourseResources] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_CourseResources_TopicId] ON [CourseResources] ([TopicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GradeItems_CourseId_SourceType_SourceId] ON [GradeItems] ([CourseId], [SourceType], [SourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    CREATE INDEX [IX_SubmissionFiles_SubmissionId] ON [SubmissionFiles] ([SubmissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221174155_MoodleParityDot4'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221174155_MoodleParityDot4', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [AvailableFrom] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [AvailableUntil] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [IsHidden] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [RequiredQuizId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [RequiredScore] decimal(5,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [SortOrder] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Topics] ADD [Summary] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [StudentAnswers] ADD [AiExplanation] nvarchar(4000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [StudentAnswers] ADD [SelectedOptionIds] nvarchar(200) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Questions] ADD [CategoryId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Questions] ADD [Type] nvarchar(20) NOT NULL DEFAULT N'Single';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [AiUsageLogs] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NULL,
        [UserId] int NOT NULL,
        [Feature] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ProviderRequestCount] int NOT NULL,
        [DurationMilliseconds] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiUsageLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [CourseAiSettings] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Feature] nvarchar(20) NOT NULL,
        [Enabled] bit NOT NULL,
        CONSTRAINT [PK_CourseAiSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseAiSettings_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [ForumThreads] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [AuthorId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [IsHidden] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [LastPostAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ForumThreads] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ForumThreads_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ForumThreads_Users_AuthorId] FOREIGN KEY ([AuthorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [MaterialSummaries] (
        [Id] int NOT NULL IDENTITY,
        [MaterialId] int NOT NULL,
        [Summary] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MaterialSummaries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MaterialSummaries_LearningMaterials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [LearningMaterials] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [CourseId] int NULL,
        [Type] nvarchar(30) NOT NULL,
        [RefId] int NULL,
        [Message] nvarchar(500) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReadAt] datetime2 NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [QuestionCategories] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_QuestionCategories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QuestionCategories_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE TABLE [ForumPosts] (
        [Id] int NOT NULL IDENTITY,
        [ThreadId] int NOT NULL,
        [AuthorId] int NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [IsHidden] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ForumPosts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ForumPosts_ForumThreads_ThreadId] FOREIGN KEY ([ThreadId]) REFERENCES [ForumThreads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ForumPosts_Users_AuthorId] FOREIGN KEY ([AuthorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_Questions_CategoryId] ON [Questions] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_AiUsageLogs_CreatedAt] ON [AiUsageLogs] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseAiSettings_CourseId_Feature] ON [CourseAiSettings] ([CourseId], [Feature]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_ForumPosts_AuthorId] ON [ForumPosts] ([AuthorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_ForumPosts_ThreadId] ON [ForumPosts] ([ThreadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_ForumThreads_AuthorId] ON [ForumThreads] ([AuthorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_ForumThreads_CourseId_LastPostAt] ON [ForumThreads] ([CourseId], [LastPostAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MaterialSummaries_MaterialId] ON [MaterialSummaries] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_ReadAt] ON [Notifications] ([UserId], [ReadAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QuestionCategories_CourseId_Name] ON [QuestionCategories] ([CourseId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    ALTER TABLE [Questions] ADD CONSTRAINT [FK_Questions_QuestionCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [QuestionCategories] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221204405_MoodleFullDot5'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221204405_MoodleFullDot5', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    ALTER TABLE [Quizzes] ADD [TopicId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    ALTER TABLE [Courses] ADD [Category] nvarchar(150) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    ALTER TABLE [Courses] ADD [Semester] nvarchar(40) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    CREATE TABLE [CourseAccesses] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [UserId] int NOT NULL,
        [LastAccessAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CourseAccesses] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    CREATE INDEX [IX_Quizzes_TopicId] ON [Quizzes] ([TopicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    CREATE INDEX [IX_CourseAccesses_CourseId] ON [CourseAccesses] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseAccesses_UserId_CourseId] ON [CourseAccesses] ([UserId], [CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222034432_HuceLmsUiDot6'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222034432_HuceLmsUiDot6', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    ALTER TABLE [Users] ADD [LastLoginAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    ALTER TABLE [Users] ADD [MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    ALTER TABLE [Courses] ADD [DeletedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    ALTER TABLE [Courses] ADD [IsHidden] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] int NOT NULL IDENTITY,
        [At] datetime2 NOT NULL,
        [ActorId] int NULL,
        [ActorName] nvarchar(100) NOT NULL DEFAULT N'',
        [Action] nvarchar(60) NOT NULL,
        [TargetType] nvarchar(40) NOT NULL DEFAULT N'',
        [TargetId] int NULL,
        [Detail] nvarchar(500) NOT NULL DEFAULT N'',
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE TABLE [CourseCategories] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NOT NULL DEFAULT N'',
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_CourseCategories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_Action_At] ON [AuditLogs] ([Action], [At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ActorId] ON [AuditLogs] ([ActorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_At] ON [AuditLogs] ([At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseCategories_Name] ON [CourseCategories] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222061828_AdminConsoleDot6'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222061828_AdminConsoleDot6', N'10.0.10');
END;

COMMIT;
GO

