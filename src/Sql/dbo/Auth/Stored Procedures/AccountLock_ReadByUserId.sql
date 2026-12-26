CREATE PROCEDURE [dbo].[AccountLock_ReadByUserId]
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
