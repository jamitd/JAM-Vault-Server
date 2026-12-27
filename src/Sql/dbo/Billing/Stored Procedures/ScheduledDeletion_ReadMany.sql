CREATE PROCEDURE [dbo].[ScheduledDeletion_ReadMany]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[ScheduledDeletionView]
END
