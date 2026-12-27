CREATE PROCEDURE [dbo].[AccountInvitation_ReadByEmail]
    @Email NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AccountInvitationView]
    WHERE
        [Email] = @Email
END
