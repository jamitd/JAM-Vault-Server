CREATE PROCEDURE [dbo].[AccountLock_Create]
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
