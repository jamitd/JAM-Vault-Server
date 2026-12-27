CREATE PROCEDURE [dbo].[AccountLock_ReadManyDue]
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
