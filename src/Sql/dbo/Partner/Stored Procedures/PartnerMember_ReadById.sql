CREATE PROCEDURE [dbo].[PartnerMember_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [Id] = @Id
END
