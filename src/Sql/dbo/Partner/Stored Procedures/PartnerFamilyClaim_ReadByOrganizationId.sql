CREATE PROCEDURE [dbo].[PartnerFamilyClaim_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerFamilyClaimView]
    WHERE
        [OrganizationId] = @OrganizationId
END
