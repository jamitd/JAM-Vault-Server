CREATE PROCEDURE [dbo].[PartnerEvent_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerEventView]
    WHERE
        [Id] = @Id
END
