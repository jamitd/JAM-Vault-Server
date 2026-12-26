CREATE PROCEDURE [dbo].[AccountLock_ReadById]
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
