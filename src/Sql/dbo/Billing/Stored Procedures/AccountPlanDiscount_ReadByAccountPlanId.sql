CREATE PROCEDURE [dbo].[AccountPlanDiscount_ReadByAccountPlanId]
    @AccountPlanId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanDiscountView]
    WHERE
        [AccountPlanId] = @AccountPlanId
END
