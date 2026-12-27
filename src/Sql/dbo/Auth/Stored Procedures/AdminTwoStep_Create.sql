CREATE PROCEDURE [dbo].[AdminTwoStep_Create]
    @Id               UNIQUEIDENTIFIER OUTPUT,
    @Email            NVARCHAR(256),
    @ProtectedSecret  NVARCHAR(MAX),
    @RecoveryCodeHash NVARCHAR(64),
    @LastUsedStep     BIGINT,
    @FailedAttempts   INT,
    @LockedUntil      DATETIME2(7) = NULL,
    @CreationDate     DATETIME2(7),
    @RevisionDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AdminTwoStep]
    (
        [Id],
        [Email],
        [ProtectedSecret],
        [RecoveryCodeHash],
        [LastUsedStep],
        [FailedAttempts],
        [LockedUntil],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @Email,
        @ProtectedSecret,
        @RecoveryCodeHash,
        @LastUsedStep,
        @FailedAttempts,
        @LockedUntil,
        @CreationDate,
        @RevisionDate
    )
END
