CREATE PROCEDURE [dbo].[AccountLock_Update]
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
