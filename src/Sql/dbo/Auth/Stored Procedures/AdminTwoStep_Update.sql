CREATE PROCEDURE [dbo].[AdminTwoStep_Update]
    @Id               UNIQUEIDENTIFIER,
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

    UPDATE
        [dbo].[AdminTwoStep]
    SET
        [Email] = @Email,
        [ProtectedSecret] = @ProtectedSecret,
        [RecoveryCodeHash] = @RecoveryCodeHash,
        [LastUsedStep] = @LastUsedStep,
        [FailedAttempts] = @FailedAttempts,
        [LockedUntil] = @LockedUntil,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
