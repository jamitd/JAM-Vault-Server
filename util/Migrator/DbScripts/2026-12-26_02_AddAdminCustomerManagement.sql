IF OBJECT_ID('[dbo].[AccountPlanDiscount]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AccountPlanDiscount]
    (
        [Id]            UNIQUEIDENTIFIER NOT NULL,
        [AccountPlanId] UNIQUEIDENTIFIER NOT NULL,
        [PercentOff]    TINYINT          NOT NULL,
        [Duration]      TINYINT          NOT NULL,
        [Source]        TINYINT          NOT NULL,
        [Reason]        NVARCHAR(200)    NOT NULL,
        [CreationDate]  DATETIME2(7)     NOT NULL,
        [RevisionDate]  DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AccountPlanDiscount] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_AccountPlanDiscount_AccountPlan] FOREIGN KEY ([AccountPlanId]) REFERENCES [dbo].[AccountPlan] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlanDiscount_AccountPlanId]
        ON [dbo].[AccountPlanDiscount]([AccountPlanId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[AccountPlanDiscountView]
AS
SELECT
    *
FROM
    [dbo].[AccountPlanDiscount]
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlanDiscount_Create]
    @Id            UNIQUEIDENTIFIER OUTPUT,
    @AccountPlanId UNIQUEIDENTIFIER,
    @PercentOff    TINYINT,
    @Duration      TINYINT,
    @Source        TINYINT,
    @Reason        NVARCHAR(200),
    @CreationDate  DATETIME2(7),
    @RevisionDate  DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AccountPlanDiscount]
    (
        [Id],
        [AccountPlanId],
        [PercentOff],
        [Duration],
        [Source],
        [Reason],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @AccountPlanId,
        @PercentOff,
        @Duration,
        @Source,
        @Reason,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlanDiscount_Update]
    @Id            UNIQUEIDENTIFIER,
    @AccountPlanId UNIQUEIDENTIFIER,
    @PercentOff    TINYINT,
    @Duration      TINYINT,
    @Source        TINYINT,
    @Reason        NVARCHAR(200),
    @CreationDate  DATETIME2(7),
    @RevisionDate  DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AccountPlanDiscount]
    SET
        [AccountPlanId] = @AccountPlanId,
        [PercentOff] = @PercentOff,
        [Duration] = @Duration,
        [Source] = @Source,
        [Reason] = @Reason,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlanDiscount_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountPlanDiscount]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlanDiscount_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanDiscountView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlanDiscount_ReadByAccountPlanId]
    @AccountPlanId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanDiscountView]
    WHERE
        [AccountPlanId] = @AccountPlanId
END
GO

IF OBJECT_ID('[dbo].[AccountInvitation]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AccountInvitation]
    (
        [Id]               UNIQUEIDENTIFIER NOT NULL,
        [Email]            NVARCHAR(256)    NOT NULL,
        [ValidUntil]       DATETIME2(7)     NULL,
        [PercentOff]       TINYINT          NULL,
        [DiscountDuration] TINYINT          NOT NULL,
        [DiscountReason]   NVARCHAR(200)    NULL,
        [SentDate]         DATETIME2(7)     NOT NULL,
        [CreationDate]     DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AccountInvitation] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountInvitation_Email]
        ON [dbo].[AccountInvitation]([Email] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[AccountInvitationView]
AS
SELECT
    *
FROM
    [dbo].[AccountInvitation]
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountInvitation_Create]
    @Id               UNIQUEIDENTIFIER OUTPUT,
    @Email            NVARCHAR(256),
    @ValidUntil       DATETIME2(7) = NULL,
    @PercentOff       TINYINT = NULL,
    @DiscountDuration TINYINT,
    @DiscountReason   NVARCHAR(200) = NULL,
    @SentDate         DATETIME2(7),
    @CreationDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AccountInvitation]
    (
        [Id],
        [Email],
        [ValidUntil],
        [PercentOff],
        [DiscountDuration],
        [DiscountReason],
        [SentDate],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @Email,
        @ValidUntil,
        @PercentOff,
        @DiscountDuration,
        @DiscountReason,
        @SentDate,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountInvitation_Update]
    @Id               UNIQUEIDENTIFIER,
    @Email            NVARCHAR(256),
    @ValidUntil       DATETIME2(7) = NULL,
    @PercentOff       TINYINT = NULL,
    @DiscountDuration TINYINT,
    @DiscountReason   NVARCHAR(200) = NULL,
    @SentDate         DATETIME2(7),
    @CreationDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AccountInvitation]
    SET
        [Email] = @Email,
        [ValidUntil] = @ValidUntil,
        [PercentOff] = @PercentOff,
        [DiscountDuration] = @DiscountDuration,
        [DiscountReason] = @DiscountReason,
        [SentDate] = @SentDate,
        [CreationDate] = @CreationDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountInvitation_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountInvitation]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountInvitation_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountInvitationView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountInvitation_ReadByEmail]
    @Email NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountInvitationView]
    WHERE
        [Email] = @Email
END
GO

IF OBJECT_ID('[dbo].[AdminTwoStep]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AdminTwoStep]
    (
        [Id]               UNIQUEIDENTIFIER NOT NULL,
        [Email]            NVARCHAR(256)    NOT NULL,
        [ProtectedSecret]  NVARCHAR(MAX)    NOT NULL,
        [RecoveryCodeHash] NVARCHAR(64)     NOT NULL,
        [LastUsedStep]     BIGINT           NOT NULL,
        [FailedAttempts]   INT              NOT NULL,
        [LockedUntil]      DATETIME2(7)     NULL,
        [CreationDate]     DATETIME2(7)     NOT NULL,
        [RevisionDate]     DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AdminTwoStep] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AdminTwoStep_Email]
        ON [dbo].[AdminTwoStep]([Email] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[AdminTwoStepView]
AS
SELECT
    *
FROM
    [dbo].[AdminTwoStep]
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminTwoStep_Create]
    @Id               UNIQUEIDENTIFIER OUTPUT,
    @Email            NVARCHAR(256),
    @ProtectedSecret  NVARCHAR(MAX),
    @RecoveryCodeHash NVARCHAR(64),
    @LastUsedStep     BIGINT,
    @FailedAttempts   INT,
    @LockedUntil      DATETIME2(7) = NULL,
    @CreationDate     DATETIME2(7),
    @RevisionDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AdminTwoStep]
    (
        [Id],
        [Email],
        [ProtectedSecret],
        [RecoveryCodeHash],
        [LastUsedStep],
        [FailedAttempts],
        [LockedUntil],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @Email,
        @ProtectedSecret,
        @RecoveryCodeHash,
        @LastUsedStep,
        @FailedAttempts,
        @LockedUntil,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminTwoStep_Update]
    @Id               UNIQUEIDENTIFIER,
    @Email            NVARCHAR(256),
    @ProtectedSecret  NVARCHAR(MAX),
    @RecoveryCodeHash NVARCHAR(64),
    @LastUsedStep     BIGINT,
    @FailedAttempts   INT,
    @LockedUntil      DATETIME2(7) = NULL,
    @CreationDate     DATETIME2(7),
    @RevisionDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AdminTwoStep]
    SET
        [Email] = @Email,
        [ProtectedSecret] = @ProtectedSecret,
        [RecoveryCodeHash] = @RecoveryCodeHash,
        [LastUsedStep] = @LastUsedStep,
        [FailedAttempts] = @FailedAttempts,
        [LockedUntil] = @LockedUntil,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminTwoStep_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AdminTwoStep]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminTwoStep_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminTwoStepView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminTwoStep_ReadByEmail]
    @Email NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminTwoStepView]
    WHERE
        [Email] = @Email
END
GO

IF OBJECT_ID('[dbo].[AdminActivity]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AdminActivity]
    (
        [Id]           UNIQUEIDENTIFIER NOT NULL,
        [AdminEmail]   NVARCHAR(256)    NOT NULL,
        [Type]         TINYINT          NOT NULL,
        [TargetType]   TINYINT          NOT NULL,
        [TargetId]     UNIQUEIDENTIFIER NULL,
        [Detail]       NVARCHAR(200)    NULL,
        [CreationDate] DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AdminActivity] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE NONCLUSTERED INDEX [IX_AdminActivity_CreationDate]
        ON [dbo].[AdminActivity]([CreationDate] ASC);

    CREATE NONCLUSTERED INDEX [IX_AdminActivity_TargetId]
        ON [dbo].[AdminActivity]([TargetId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[AdminActivityView]
AS
SELECT
    *
FROM
    [dbo].[AdminActivity]
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminActivity_Create]
    @Id           UNIQUEIDENTIFIER OUTPUT,
    @AdminEmail   NVARCHAR(256),
    @Type         TINYINT,
    @TargetType   TINYINT,
    @TargetId     UNIQUEIDENTIFIER = NULL,
    @Detail       NVARCHAR(200) = NULL,
    @CreationDate DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AdminActivity]
    (
        [Id],
        [AdminEmail],
        [Type],
        [TargetType],
        [TargetId],
        [Detail],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @AdminEmail,
        @Type,
        @TargetType,
        @TargetId,
        @Detail,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AdminActivity_ReadMany]
    @TargetId UNIQUEIDENTIFIER = NULL,
    @Skip INT,
    @Take INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminActivityView]
    WHERE
        @TargetId IS NULL
        OR [TargetId] = @TargetId
    ORDER BY
        [CreationDate] DESC,
        [Id] DESC
    OFFSET @Skip ROWS
    FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE)
END
GO

CREATE OR ALTER VIEW [dbo].[CustomerView]
AS
-- Every organization. An organization is invited until its first owner has set it up.
SELECT
    CAST(0 AS TINYINT) AS [Kind],
    O.[Id],
    O.[Name],
    O.[BillingEmail] AS [Email],
    AP.[Type],
    AP.[ValidUntil],
    AP.[SuspendedDate],
    O.[Seats],
    CAST(CASE WHEN O.[Status] = 0 THEN 1 ELSE 0 END AS BIT) AS [Invited],
    O.[CreationDate]
FROM
    [dbo].[Organization] O
LEFT JOIN
    [dbo].[AccountPlan] AP ON AP.[OrganizationId] = O.[Id]

UNION ALL

-- People with a plan of their own, and people who belong to no organization
SELECT
    CAST(1 AS TINYINT) AS [Kind],
    U.[Id],
    U.[Name],
    U.[Email],
    AP.[Type],
    AP.[ValidUntil],
    AP.[SuspendedDate],
    CAST(NULL AS INT) AS [Seats],
    CAST(0 AS BIT) AS [Invited],
    U.[CreationDate]
FROM
    [dbo].[User] U
LEFT JOIN
    [dbo].[AccountPlan] AP ON AP.[UserId] = U.[Id]
WHERE
    AP.[Id] IS NOT NULL
    OR NOT EXISTS (SELECT 1 FROM [dbo].[OrganizationUser] OU WHERE OU.[UserId] = U.[Id])

UNION ALL

-- Individuals who have not signed up yet
SELECT
    CAST(2 AS TINYINT) AS [Kind],
    AI.[Id],
    CAST(NULL AS NVARCHAR(50)) AS [Name],
    AI.[Email],
    CAST(1 AS TINYINT) AS [Type],
    AI.[ValidUntil],
    CAST(NULL AS DATETIME2(7)) AS [SuspendedDate],
    CAST(NULL AS INT) AS [Seats],
    CAST(1 AS BIT) AS [Invited],
    AI.[CreationDate]
FROM
    [dbo].[AccountInvitation] AI
GO

CREATE OR ALTER PROCEDURE [dbo].[Customer_Search]
    @Search NVARCHAR(256) = NULL,
    @Type TINYINT = NULL,
    @Filter TINYINT,
    @Now DATETIME2(7),
    @GraceStart DATETIME2(7),
    @EndingBefore DATETIME2(7),
    @Skip INT,
    @Take INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        C.*
    FROM
        [dbo].[CustomerView] C
    WHERE
        (
            @Search IS NULL
            OR CHARINDEX(@Search, C.[Name]) > 0
            OR CHARINDEX(@Search, C.[Email]) > 0
            OR EXISTS (
                SELECT 1
                FROM [dbo].[OrganizationUser] OU
                LEFT JOIN [dbo].[User] U ON U.[Id] = OU.[UserId]
                WHERE
                    C.[Kind] = 0
                    AND OU.[OrganizationId] = C.[Id]
                    AND CHARINDEX(@Search, COALESCE(U.[Email], OU.[Email])) > 0
            )
        )
        AND (@Type IS NULL OR C.[Type] = @Type)
        AND (
            @Filter = 0
            OR (@Filter = 1 AND C.[Invited] = 1)
            OR (@Filter = 2 AND C.[SuspendedDate] IS NULL AND C.[Invited] = 0 AND C.[ValidUntil] < @EndingBefore
                AND C.[ValidUntil] > CASE WHEN C.[Type] = 0 THEN @Now ELSE @GraceStart END)
            OR (@Filter = 3 AND (
                C.[SuspendedDate] IS NOT NULL
                OR (C.[Type] = 0 AND C.[ValidUntil] <= @Now)
                OR (C.[Type] <> 0 AND C.[ValidUntil] <= @GraceStart)
            ))
            OR (@Filter = 4 AND C.[Type] IS NULL)
        )
    ORDER BY
        C.[CreationDate] DESC,
        C.[Id] DESC
    OFFSET @Skip ROWS
    FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE)
END
GO

CREATE OR ALTER PROCEDURE [dbo].[Customer_ReadCounts]
    @Now DATETIME2(7),
    @GraceStart DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 0 THEN 1 END) AS [Businesses],
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 1 THEN 1 END) AS [Individuals],
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 2 THEN 1 END) AS [Families],
        COUNT(CASE WHEN C.[Type] IS NULL THEN 1 END) AS [NoPlan],
        COUNT(CASE WHEN C.[Invited] = 1 THEN 1 END) AS [Invited],
        COUNT(CASE WHEN (
            C.[SuspendedDate] IS NOT NULL
            OR (C.[Type] = 0 AND C.[ValidUntil] <= @Now)
            OR (C.[Type] <> 0 AND C.[ValidUntil] <= @GraceStart)
        ) THEN 1 END) AS [ViewOnly]
    FROM
        [dbo].[CustomerView] C
END
GO
