CREATE PROCEDURE [dbo].[PartnerMember_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
END
