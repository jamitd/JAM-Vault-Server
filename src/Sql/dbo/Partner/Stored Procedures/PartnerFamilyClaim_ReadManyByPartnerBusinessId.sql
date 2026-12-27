CREATE PROCEDURE [dbo].[PartnerFamilyClaim_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        C.*
    FROM
        [dbo].[PartnerFamilyClaimView] C
    INNER JOIN
        [dbo].[PartnerMember] M ON M.[Id] = C.[PartnerMemberId]
    WHERE
        M.[PartnerBusinessId] = @PartnerBusinessId
END
