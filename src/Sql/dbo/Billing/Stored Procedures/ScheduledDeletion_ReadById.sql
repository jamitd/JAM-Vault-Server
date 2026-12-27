CREATE PROCEDURE [dbo].[ScheduledDeletion_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[ScheduledDeletionView]
    WHERE
        [Id] = @Id
END
