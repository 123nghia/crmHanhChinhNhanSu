PRINT 'Applying migration V113: employee evaluation criteria and attachments...';
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluationCriteria]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmployeeEvaluationCriteria]
    (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [Title] NVARCHAR(300) NOT NULL,
        [Description] NVARCHAR(1000) NULL,
        [TargetStep] VARCHAR(30) NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_TargetStep] DEFAULT('EMPLOYEE'),
        [QuestionType] VARCHAR(30) NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_QuestionType] DEFAULT('TEXT'),
        [IsRequired] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_IsRequired] DEFAULT(0),
        [SortOrder] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_SortOrder] DEFAULT(0),
        [CreateAt] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_CreateAt] DEFAULT(GETDATE()),
        [CreatedBy] INT NULL,
        [UpdateAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        [Deleted] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_Deleted] DEFAULT(0),
        [IsActive] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriteria_IsActive] DEFAULT(1)
    );

    CREATE INDEX [IX_EmployeeEvaluationCriteria_TargetStep] ON [dbo].[EmployeeEvaluationCriteria]([TargetStep], [IsActive], [SortOrder]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluationCriterionResponses]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmployeeEvaluationCriterionResponses]
    (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [EvaluationId] INT NOT NULL,
        [CriterionId] INT NOT NULL,
        [AnswerStep] VARCHAR(30) NOT NULL,
        [AnswerText] NVARCHAR(MAX) NULL,
        [ScoreValue] INT NULL,
        [AnswerBy] INT NOT NULL,
        [CreateAt] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriterionResponses_CreateAt] DEFAULT(GETDATE()),
        [CreatedBy] INT NULL,
        [UpdateAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        [Deleted] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriterionResponses_Deleted] DEFAULT(0),
        [IsActive] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluationCriterionResponses_IsActive] DEFAULT(1)
    );

    CREATE INDEX [IX_EmployeeEvaluationCriterionResponses_Evaluation] ON [dbo].[EmployeeEvaluationCriterionResponses]([EvaluationId], [AnswerStep], [CriterionId]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_EmployeeEvaluationCriterionResponses_OneAnswer' AND object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluationCriterionResponses]'))
BEGIN
    CREATE UNIQUE INDEX [UX_EmployeeEvaluationCriterionResponses_OneAnswer]
    ON [dbo].[EmployeeEvaluationCriterionResponses]([EvaluationId], [CriterionId], [AnswerStep])
    WHERE [Deleted] = 0;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluationAttachments]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmployeeEvaluationAttachments]
    (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [EvaluationId] INT NOT NULL,
        [StepCode] VARCHAR(30) NOT NULL,
        [OriginalFileName] NVARCHAR(255) NOT NULL,
        [StoredFileName] NVARCHAR(255) NOT NULL,
        [FilePath] NVARCHAR(500) NOT NULL,
        [ContentType] NVARCHAR(200) NULL,
        [FileSize] BIGINT NULL,
        [UploadedBy] INT NOT NULL,
        [CreateAt] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluationAttachments_CreateAt] DEFAULT(GETDATE()),
        [CreatedBy] INT NULL,
        [UpdateAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        [Deleted] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluationAttachments_Deleted] DEFAULT(0),
        [IsActive] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluationAttachments_IsActive] DEFAULT(1)
    );

    CREATE INDEX [IX_EmployeeEvaluationAttachments_Evaluation] ON [dbo].[EmployeeEvaluationAttachments]([EvaluationId], [StepCode], [CreateAt] DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[EmployeeEvaluationCriteria] WHERE [Title] = N'Tự đánh giá mức độ hoàn thành công việc' AND [TargetStep] = 'EMPLOYEE')
BEGIN
    INSERT INTO [dbo].[EmployeeEvaluationCriteria] ([Title], [Description], [TargetStep], [QuestionType], [IsRequired], [SortOrder], [CreatedBy], [UpdatedBy], [CreateAt], [UpdateAt], [Deleted], [IsActive])
    VALUES
    (N'Tự đánh giá mức độ hoàn thành công việc', N'Nhân viên tự chấm điểm từ 1 đến 10.', 'EMPLOYEE', 'SCORE', 1, 10, 0, 0, GETDATE(), GETDATE(), 0, 1),
    (N'Kết quả nổi bật trong thời gian thử việc', N'Liệt kê các kết quả hoặc nhiệm vụ đã hoàn thành.', 'EMPLOYEE', 'TEXT', 1, 20, 0, 0, GETDATE(), GETDATE(), 0, 1),
    (N'Mức độ đáp ứng yêu cầu công việc', N'Quản lý chấm điểm từ 1 đến 10.', 'MANAGER', 'SCORE', 1, 10, 0, 0, GETDATE(), GETDATE(), 0, 1),
    (N'Thái độ, kỷ luật và phối hợp', N'Nhận xét của quản lý về thái độ làm việc và phối hợp đội nhóm.', 'MANAGER', 'TEXT', 1, 20, 0, 0, GETDATE(), GETDATE(), 0, 1),
    (N'Đề xuất tuyển dụng sau thử việc', N'HCNS tổng hợp đề xuất trước khi trình BGĐ.', 'HR', 'TEXT', 1, 10, 0, 0, GETDATE(), GETDATE(), 0, 1);
END
GO

PRINT 'Migration V113 completed successfully.';
GO
