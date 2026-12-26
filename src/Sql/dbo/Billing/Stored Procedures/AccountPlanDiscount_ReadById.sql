CREATE PROCEDURE [dbo].[AccountPlanDiscount_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanDiscountView]
    WHERE
        [Id] = @Id
END
