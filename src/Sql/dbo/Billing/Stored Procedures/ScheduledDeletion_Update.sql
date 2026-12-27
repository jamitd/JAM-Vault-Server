CREATE PROCEDURE [dbo].[ScheduledDeletion_Update]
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
