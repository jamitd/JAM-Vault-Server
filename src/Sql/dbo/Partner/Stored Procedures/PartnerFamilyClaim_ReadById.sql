CREATE PROCEDURE [dbo].[PartnerFamilyClaim_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerFamilyClaimView]
    WHERE
        [Id] = @Id
END
