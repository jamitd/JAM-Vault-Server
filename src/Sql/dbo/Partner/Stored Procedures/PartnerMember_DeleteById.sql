CREATE PROCEDURE [dbo].[PartnerMember_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerMember]
    WHERE
        [Id] = @Id
END
