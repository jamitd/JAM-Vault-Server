CREATE PROCEDURE [dbo].[AccountLock_DeleteById]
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
