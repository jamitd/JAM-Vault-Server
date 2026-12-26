CREATE PROCEDURE [dbo].[AccountPlan_Create]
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
