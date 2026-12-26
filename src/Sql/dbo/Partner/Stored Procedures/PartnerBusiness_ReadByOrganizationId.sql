CREATE PROCEDURE [dbo].[PartnerBusiness_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [OrganizationId] = @OrganizationId
END
