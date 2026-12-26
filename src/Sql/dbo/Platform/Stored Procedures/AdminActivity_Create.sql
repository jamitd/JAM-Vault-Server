CREATE PROCEDURE [dbo].[AdminActivity_Create]
    @Id           UNIQUEIDENTIFIER OUTPUT,
    @AdminEmail   NVARCHAR(256),
    @Type         TINYINT,
    @TargetType   TINYINT,
    @TargetId     UNIQUEIDENTIFIER = NULL,
    @Detail       NVARCHAR(200) = NULL,
    @CreationDate DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AdminActivity]
    (
        [Id],
        [AdminEmail],
        [Type],
        [TargetType],
        [TargetId],
        [Detail],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @AdminEmail,
        @Type,
        @TargetType,
        @TargetId,
        @Detail,
        @CreationDate
    )
END
