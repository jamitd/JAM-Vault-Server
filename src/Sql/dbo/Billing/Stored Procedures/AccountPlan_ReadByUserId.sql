CREATE PROCEDURE [dbo].[AccountPlan_ReadByUserId]
    @UserId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [UserId] = @UserId
END
