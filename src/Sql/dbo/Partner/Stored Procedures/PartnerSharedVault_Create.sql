CREATE PROCEDURE [dbo].[PartnerSharedVault_Create]
    @Id              UNIQUEIDENTIFIER OUTPUT,
    @CollectionId    UNIQUEIDENTIFIER,
    @Name            NVARCHAR(200),
    @CanEdit         BIT,
    @StudentsAllowed BIT,
    @CreationDate    DATETIME2(7),
    @RevisionDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerSharedVault]
    (
        [Id],
        [CollectionId],
        [Name],
        [CanEdit],
        [StudentsAllowed],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @CollectionId,
        @Name,
        @CanEdit,
        @StudentsAllowed,
        @CreationDate,
        @RevisionDate
    )
END
