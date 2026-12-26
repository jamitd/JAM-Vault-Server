CREATE PROCEDURE [dbo].[PartnerSharedVault_ReadManyByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        V.*
    FROM
        [dbo].[PartnerSharedVaultView] V
    INNER JOIN
        [dbo].[Collection] C ON C.[Id] = V.[CollectionId]
    WHERE
        C.[OrganizationId] = @OrganizationId
END
