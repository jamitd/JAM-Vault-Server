CREATE PROCEDURE [dbo].[PartnerEvent_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerEvent]
    WHERE
        [Id] = @Id
END
