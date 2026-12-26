CREATE PROCEDURE [dbo].[PartnerSharedVault_Update]
    @Id              UNIQUEIDENTIFIER,
    @CollectionId    UNIQUEIDENTIFIER,
    @Name            NVARCHAR(200),
    @CanEdit         BIT,
    @StudentsAllowed BIT,
    @CreationDate    DATETIME2(7),
    @RevisionDate    DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerSharedVault]
    SET
        [CollectionId] = @CollectionId,
        [Name] = @Name,
        [CanEdit] = @CanEdit,
        [StudentsAllowed] = @StudentsAllowed,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
