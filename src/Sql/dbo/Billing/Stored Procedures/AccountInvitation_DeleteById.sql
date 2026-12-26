CREATE PROCEDURE [dbo].[AccountInvitation_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountInvitation]
    WHERE
        [Id] = @Id
END
