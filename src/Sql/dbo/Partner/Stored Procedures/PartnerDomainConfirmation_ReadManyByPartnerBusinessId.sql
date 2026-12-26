CREATE PROCEDURE [dbo].[PartnerDomainConfirmation_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerDomainConfirmationView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
    ORDER BY
        [CreationDate] ASC
END
