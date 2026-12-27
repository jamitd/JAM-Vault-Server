CREATE PROCEDURE [dbo].[AccountInvitation_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountInvitationView]
    WHERE
        [Id] = @Id
END
