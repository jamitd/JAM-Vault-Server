CREATE PROCEDURE [dbo].[PartnerSharedVault_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerSharedVaultView]
    WHERE
        [Id] = @Id
END
