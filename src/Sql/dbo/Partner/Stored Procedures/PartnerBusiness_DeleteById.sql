CREATE PROCEDURE [dbo].[PartnerBusiness_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerBusiness]
    WHERE
        [Id] = @Id
END
