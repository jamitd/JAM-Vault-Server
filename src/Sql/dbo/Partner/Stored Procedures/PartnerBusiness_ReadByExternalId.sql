CREATE PROCEDURE [dbo].[PartnerBusiness_ReadByExternalId]
    @ExternalId NVARCHAR(64)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [ExternalId] = @ExternalId
END
