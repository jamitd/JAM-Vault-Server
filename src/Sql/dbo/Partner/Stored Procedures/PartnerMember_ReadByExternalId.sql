CREATE PROCEDURE [dbo].[PartnerMember_ReadByExternalId]
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @ExternalId NVARCHAR(64)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
        AND [ExternalId] = @ExternalId
END
