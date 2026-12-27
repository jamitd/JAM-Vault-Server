IF OBJECT_ID('[dbo].[ScheduledDeletion]') IS NULL
BEGIN
    CREATE TABLE [dbo].[ScheduledDeletion]
    (
        [Id]             UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId] UNIQUEIDENTIFIER NULL,
        [UserId]         UNIQUEIDENTIFIER NULL,
        [DeletionDate]   DATETIME2(7)     NOT NULL,
        [WarnedDays]     INT              NULL,
        [WarnedDate]     DATETIME2(7)     NULL,
        [CreationDate]   DATETIME2(7)     NOT NULL,
        [RevisionDate]   DATETIME2(7)     NOT NULL,
        CONSTRAINT [PK_ScheduledDeletion] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_ScheduledDeletion_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ScheduledDeletion_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [CK_ScheduledDeletion_OneHolder] CHECK (([OrganizationId] IS NULL AND [UserId] IS NOT NULL) OR ([OrganizationId] IS NOT NULL AND [UserId] IS NULL))
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_ScheduledDeletion_OrganizationId]
        ON [dbo].[ScheduledDeletion]([OrganizationId] ASC)
        WHERE [OrganizationId] IS NOT NULL;

    CREATE UNIQUE NONCLUSTERED INDEX [IX_ScheduledDeletion_UserId]
        ON [dbo].[ScheduledDeletion]([UserId] ASC)
        WHERE [UserId] IS NOT NULL;
END
GO

CREATE OR ALTER VIEW [dbo].[ScheduledDeletionView]
AS
SELECT
    *
FROM
    [dbo].[ScheduledDeletion]
GO

CREATE OR ALTER PROCEDURE [dbo].[ScheduledDeletion_Create]
    @Id             UNIQUEIDENTIFIER OUTPUT,
    @OrganizationId UNIQUEIDENTIFIER = NULL,
    @UserId         UNIQUEIDENTIFIER = NULL,
    @DeletionDate   DATETIME2(7),
    @WarnedDays     INT = NULL,
    @WarnedDate     DATETIME2(7) = NULL,
    @CreationDate   DATETIME2(7),
    @RevisionDate   DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[ScheduledDeletion]
    (
        [Id],
        [OrganizationId],
        [UserId],
        [DeletionDate],
        [WarnedDays],
        [WarnedDate],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @OrganizationId,
        @UserId,
        @DeletionDate,
        @WarnedDays,
        @WarnedDate,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[ScheduledDeletion_Update]
    @Id             UNIQUEIDENTIFIER,
    @OrganizationId UNIQUEIDENTIFIER = NULL,
    @UserId         UNIQUEIDENTIFIER = NULL,
    @DeletionDate   DATETIME2(7),
    @WarnedDays     INT = NULL,
    @WarnedDate     DATETIME2(7) = NULL,
    @CreationDate   DATETIME2(7),
    @RevisionDate   DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[ScheduledDeletion]
    SET
        [OrganizationId] = @OrganizationId,
        [UserId] = @UserId,
        [DeletionDate] = @DeletionDate,
        [WarnedDays] = @WarnedDays,
        [WarnedDate] = @WarnedDate,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[ScheduledDeletion_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[ScheduledDeletion]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[ScheduledDeletion_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[ScheduledDeletionView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[ScheduledDeletion_ReadMany]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[ScheduledDeletionView]
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountLock_ReadManyDue]
    @Now DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountLockView]
    WHERE
        [DeletionDate] <= @Now
END
GO

CREATE OR ALTER PROCEDURE [dbo].[AccountPlan_ReadManyPersonalEndedBefore]
    @Date DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [Type] <> 0 -- 0 = Business
        AND [ValidUntil] <= @Date
END
GO
