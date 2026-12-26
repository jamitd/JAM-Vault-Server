IF OBJECT_ID('[dbo].[AccountPlan]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AccountPlan]
    (
        [Id]             UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId] UNIQUEIDENTIFIER NULL,
        [UserId]         UNIQUEIDENTIFIER NULL,
        [Type]           TINYINT          NOT NULL,
        [ValidUntil]     DATETIME2(7)     NULL,
        [SuspendedDate]  DATETIME2(7)     NULL,
        [CreationDate]   DATETIME2(7)     NOT NULL,
        [RevisionDate]   DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AccountPlan] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_AccountPlan_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AccountPlan_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [CK_AccountPlan_OneHolder] CHECK (([OrganizationId] IS NULL AND [UserId] IS NOT NULL) OR ([OrganizationId] IS NOT NULL AND [UserId] IS NULL))
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlan_OrganizationId]
        ON [dbo].[AccountPlan]([OrganizationId] ASC)
        WHERE [OrganizationId] IS NOT NULL;

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlan_UserId]
        ON [dbo].[AccountPlan]([UserId] ASC)
        WHERE [UserId] IS NOT NULL;
END
GO

CREATE OR ALTER VIEW [dbo].[AccountPlanView]
AS
SELECT
    *
FROM
    [dbo].[AccountPlan]
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_Create]
    @Id              UNIQUEIDENTIFIER OUTPUT,
    @OrganizationId  UNIQUEIDENTIFIER = NULL,
    @UserId          UNIQUEIDENTIFIER = NULL,
    @Type            TINYINT,
    @ValidUntil      DATETIME2(7) = NULL,
    @SuspendedDate   DATETIME2(7) = NULL,
    @CreationDate    DATETIME2(7),
    @RevisionDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AccountPlan]
    (
        [Id],
        [OrganizationId],
        [UserId],
        [Type],
        [ValidUntil],
        [SuspendedDate],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @OrganizationId,
        @UserId,
        @Type,
        @ValidUntil,
        @SuspendedDate,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_Update]
    @Id              UNIQUEIDENTIFIER,
    @OrganizationId  UNIQUEIDENTIFIER = NULL,
    @UserId          UNIQUEIDENTIFIER = NULL,
    @Type            TINYINT,
    @ValidUntil      DATETIME2(7) = NULL,
    @SuspendedDate   DATETIME2(7) = NULL,
    @CreationDate    DATETIME2(7),
    @RevisionDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AccountPlan]
    SET
        [OrganizationId] = @OrganizationId,
        [UserId] = @UserId,
        [Type] = @Type,
        [ValidUntil] = @ValidUntil,
        [SuspendedDate] = @SuspendedDate,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountPlan]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [OrganizationId] = @OrganizationId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_ReadByUserId]
    @UserId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [UserId] = @UserId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_ReadSourcesByUserId]
    @UserId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    -- The plan the user pays for personally
    SELECT
        CAST(NULL AS UNIQUEIDENTIFIER) AS [OrganizationId],
        AP.[Id] AS [PlanId],
        AP.[Type],
        AP.[ValidUntil],
        AP.[SuspendedDate]
    FROM
        [dbo].[AccountPlanView] AP
    WHERE
        AP.[UserId] = @UserId

    UNION ALL

    -- Every organization the user belongs to, with its plan if it has one
    SELECT
        OU.[OrganizationId],
        AP.[Id] AS [PlanId],
        AP.[Type],
        AP.[ValidUntil],
        AP.[SuspendedDate]
    FROM
        [dbo].[OrganizationUserView] OU
    INNER JOIN
        [dbo].[OrganizationView] O ON O.[Id] = OU.[OrganizationId]
    LEFT JOIN
        [dbo].[AccountPlanView] AP ON AP.[OrganizationId] = OU.[OrganizationId]
    WHERE
        OU.[UserId] = @UserId
        AND OU.[Status] = 2 -- Confirmed
        AND O.[Enabled] = 1
END
GO

IF OBJECT_ID('[dbo].[AccountLock]') IS NULL
BEGIN
    CREATE TABLE [dbo].[AccountLock]
    (
        [Id]             UNIQUEIDENTIFIER NOT NULL,
        [UserId]         UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
        [DeletionDate]   DATETIME2(7)     NOT NULL,
        [CreationDate]   DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_AccountLock] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_AccountLock_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountLock_UserId]
        ON [dbo].[AccountLock]([UserId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[AccountLockView]
AS
SELECT
    *
FROM
    [dbo].[AccountLock]
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_Create]
    @Id              UNIQUEIDENTIFIER OUTPUT,
    @UserId          UNIQUEIDENTIFIER,
    @OrganizationId  UNIQUEIDENTIFIER,
    @DeletionDate    DATETIME2(7),
    @CreationDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AccountLock]
    (
        [Id],
        [UserId],
        [OrganizationId],
        [DeletionDate],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @UserId,
        @OrganizationId,
        @DeletionDate,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_Update]
    @Id              UNIQUEIDENTIFIER,
    @UserId          UNIQUEIDENTIFIER,
    @OrganizationId  UNIQUEIDENTIFIER,
    @DeletionDate    DATETIME2(7),
    @CreationDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AccountLock]
    SET
        [UserId] = @UserId,
        [OrganizationId] = @OrganizationId,
        [DeletionDate] = @DeletionDate,
        [CreationDate] = @CreationDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountLock]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountLockView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_ReadByUserId]
    @UserId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountLockView]
    WHERE
        [UserId] = @UserId
END
GO
