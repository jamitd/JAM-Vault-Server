CREATE PROCEDURE [dbo].[AccountPlan_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountPlanView]
    WHERE
        [OrganizationId] = @OrganizationId
END
