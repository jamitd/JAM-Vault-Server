CREATE PROCEDURE [dbo].[PartnerBusiness_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [Id] = @Id
END
