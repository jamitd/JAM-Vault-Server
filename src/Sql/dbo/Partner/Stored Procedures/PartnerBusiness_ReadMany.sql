CREATE PROCEDURE [dbo].[PartnerBusiness_ReadMany]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
END
