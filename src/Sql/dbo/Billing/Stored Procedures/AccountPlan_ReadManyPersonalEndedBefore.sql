CREATE PROCEDURE [dbo].[AccountPlan_ReadManyPersonalEndedBefore]
    @Date DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [Type] <> 0 -- 0 = Business
        AND [ValidUntil] <= @Date
END
