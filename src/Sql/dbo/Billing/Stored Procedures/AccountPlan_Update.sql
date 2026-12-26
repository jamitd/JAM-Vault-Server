CREATE PROCEDURE [dbo].[AccountPlan_Update]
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
