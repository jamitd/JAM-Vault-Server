CREATE PROCEDURE [dbo].[ScheduledDeletion_Create]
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
