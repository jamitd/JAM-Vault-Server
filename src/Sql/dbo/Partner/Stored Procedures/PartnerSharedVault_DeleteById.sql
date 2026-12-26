CREATE PROCEDURE [dbo].[PartnerSharedVault_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerSharedVault]
    WHERE
        [Id] = @Id
END
