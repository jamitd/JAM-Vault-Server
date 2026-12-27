CREATE PROCEDURE [dbo].[PartnerFamilyClaim_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerFamilyClaim]
    WHERE
        [Id] = @Id
END
