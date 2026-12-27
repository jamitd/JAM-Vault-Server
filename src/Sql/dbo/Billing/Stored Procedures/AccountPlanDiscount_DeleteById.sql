CREATE PROCEDURE [dbo].[AccountPlanDiscount_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountPlanDiscount]
    WHERE
        [Id] = @Id
END
