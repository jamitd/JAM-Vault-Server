CREATE PROCEDURE [dbo].[AccountPlan_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [Id] = @Id
END
