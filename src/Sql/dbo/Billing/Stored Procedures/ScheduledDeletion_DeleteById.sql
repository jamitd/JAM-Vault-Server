CREATE PROCEDURE [dbo].[ScheduledDeletion_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[ScheduledDeletion]
    WHERE
        [Id] = @Id
END
