PRINT 'Applying migration V112: employee evaluation workflow...';
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluations]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmployeeEvaluations]
    (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [EmployeeId] INT NOT NULL,
        [ManagerId] INT NULL,
        [ProbationStartDate] DATE NOT NULL,
        [ProbationEndDate] DATE NOT NULL,
        [Status] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluations_Status] DEFAULT(0),
        [SurveySentAt] DATETIME NULL,
        [EmployeeSubmittedAt] DATETIME NULL,
        [ManagerSubmittedAt] DATETIME NULL,
        [HrSubmittedAt] DATETIME NULL,
        [BgdApprovedAt] DATETIME NULL,
        [EmployeeSelfScore] INT NULL,
        [EmployeeSelfReview] NVARCHAR(MAX) NULL,
        [EmployeeDifficulties] NVARCHAR(MAX) NULL,
        [EmployeeProposal] NVARCHAR(MAX) NULL,
        [ManagerScore] INT NULL,
        [ManagerWorkResult] NVARCHAR(MAX) NULL,
        [ManagerStrengths] NVARCHAR(MAX) NULL,
        [ManagerImprovements] NVARCHAR(MAX) NULL,
        [ManagerRecommendation] NVARCHAR(100) NULL,
        [HrReviewerId] INT NULL,
        [HrComment] NVARCHAR(MAX) NULL,
        [HrRecommendation] NVARCHAR(100) NULL,
        [BgdApproverId] INT NULL,
        [BgdDecision] NVARCHAR(100) NULL,
        [BgdComment] NVARCHAR(MAX) NULL,
        [FinalResult] NVARCHAR(200) NULL,
        [CreateAt] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluations_CreateAt] DEFAULT(GETDATE()),
        [CreatedBy] INT NULL,
        [UpdateAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        [Deleted] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluations_Deleted] DEFAULT(0),
        [IsActive] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluations_IsActive] DEFAULT(1)
    );

    CREATE INDEX [IX_EmployeeEvaluations_Status] ON [dbo].[EmployeeEvaluations]([Status], [ProbationEndDate]);
    CREATE INDEX [IX_EmployeeEvaluations_Employee] ON [dbo].[EmployeeEvaluations]([EmployeeId], [ProbationEndDate] DESC);
    CREATE INDEX [IX_EmployeeEvaluations_Manager] ON [dbo].[EmployeeEvaluations]([ManagerId], [Status], [ProbationEndDate]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_EmployeeEvaluations_Employee_ProbationEnd' AND object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluations]'))
BEGIN
    CREATE UNIQUE INDEX [UX_EmployeeEvaluations_Employee_ProbationEnd]
    ON [dbo].[EmployeeEvaluations]([EmployeeId], [ProbationEndDate])
    WHERE [Deleted] = 0;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmployeeEvaluationHistories]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmployeeEvaluationHistories]
    (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [EvaluationId] INT NOT NULL,
        [Action] NVARCHAR(50) NOT NULL,
        [ActionBy] INT NOT NULL,
        [ActionTime] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluationHistories_ActionTime] DEFAULT(GETDATE()),
        [Comment] NVARCHAR(MAX) NULL,
        [StatusAfter] INT NOT NULL,
        [CreateAt] DATETIME NOT NULL CONSTRAINT [DF_EmployeeEvaluationHistories_CreateAt] DEFAULT(GETDATE()),
        [CreatedBy] INT NULL,
        [UpdateAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        [Deleted] BIT NOT NULL CONSTRAINT [DF_EmployeeEvaluationHistories_Deleted] DEFAULT(0),
        [IsActive] INT NOT NULL CONSTRAINT [DF_EmployeeEvaluationHistories_IsActive] DEFAULT(1)
    );

    CREATE INDEX [IX_EmployeeEvaluationHistories_Evaluation] ON [dbo].[EmployeeEvaluationHistories]([EvaluationId], [ActionTime] DESC, [Id] DESC);
END
GO

IF EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[AppPages]') AND type in (N'U'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [dbo].[AppPages] WHERE [Code] = 'EmployeeEvaluation')
    BEGIN
        INSERT INTO [dbo].[AppPages] ([Code], [Name], [Group], [OrderIndex], [IsActive])
        VALUES ('EmployeeEvaluation', N'Danh gia nhan vien', N'Nhan su', 42, 1);
    END
END
GO

IF EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RoleAllow]') AND type in (N'U'))
BEGIN
    DECLARE @ViewRoles TABLE (RoleCode VARCHAR(20), IsApprove BIT);
    INSERT INTO @ViewRoles (RoleCode, IsApprove)
    VALUES ('1', 1), ('2', 0), ('3', 1), ('4', 0), ('6', 0), ('7', 0), ('8', 1), ('9', 1);

    INSERT INTO [dbo].[RoleAllow] ([RoleCode], [PageCode], [IsView], [IsAdd], [IsEdit], [IsDelete], [IsApprove])
    SELECT vr.RoleCode, 'EmployeeEvaluation', 1, 1, 1, 0, vr.IsApprove
    FROM @ViewRoles vr
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM [dbo].[RoleAllow] ra
        WHERE ra.RoleCode = vr.RoleCode
          AND ra.PageCode = 'EmployeeEvaluation'
    );
END
GO

PRINT 'Migration V112 completed successfully.';
GO
