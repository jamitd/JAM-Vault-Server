IF COL_LENGTH('[dbo].[PartnerMember]', 'LeavingEmailsOff') IS NULL
BEGIN
    ALTER TABLE [dbo].[PartnerMember] ADD
        [LeavingEmailsOff] BIT NOT NULL CONSTRAINT [DF_PartnerMember_LeavingEmailsOff] DEFAULT (0),
        [LeavingEmailDays] INT NULL,
        [LeavingEmailLeavesAt] DATETIME2(7) NULL;
END
GO

EXECUTE sp_refreshview N'[dbo].[PartnerMemberView]'
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_Create]
    @Id                    UNIQUEIDENTIFIER OUTPUT,
    @PartnerBusinessId     UNIQUEIDENTIFIER,
    @ExternalId            NVARCHAR(64),
    @Revision              BIGINT,
    @RequestHash           NVARCHAR(64),
    @Type                  TINYINT,
    @Name                  NVARCHAR(200),
    @Email                 NVARCHAR(256),
    @WorkVault             BIT,
    @Role                  TINYINT,
    @RoleApproved          BIT,
    @Status                TINYINT,
    @LeavesAt              DATETIME2(7) = NULL,
    @SharedVaults          NVARCHAR(MAX),
    @OrganizationUserId    UNIQUEIDENTIFIER = NULL,
    @NewEmail              NVARCHAR(256) = NULL,
    @NewEmailRequestedDate DATETIME2(7) = NULL,
    @NewEmailConfirmedDate DATETIME2(7) = NULL,
    @LockedDate            DATETIME2(7) = NULL,
    @RemovalDate           DATETIME2(7) = NULL,
    @PendingChange         TINYINT = NULL,
    @PendingReason         TINYINT = NULL,
    @PendingRole           TINYINT = NULL,
    @PendingEmail          NVARCHAR(256) = NULL,
    @PendingLeavesAt       DATETIME2(7) = NULL,
    @PendingRequestedDate  DATETIME2(7) = NULL,
    @PendingExpirationDate DATETIME2(7) = NULL,
    @PendingNotified       BIT,
    @NotifiedState         NVARCHAR(64),
    @CreationDate          DATETIME2(7),
    @RevisionDate          DATETIME2(7),
    @LeavingEmailsOff      BIT = 0,
    @LeavingEmailDays      INT = NULL,
    @LeavingEmailLeavesAt  DATETIME2(7) = NULL
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerMember]
    (
        [Id],
        [PartnerBusinessId],
        [ExternalId],
        [Revision],
        [RequestHash],
        [Type],
        [Name],
        [Email],
        [WorkVault],
        [Role],
        [RoleApproved],
        [Status],
        [LeavesAt],
        [SharedVaults],
        [OrganizationUserId],
        [NewEmail],
        [NewEmailRequestedDate],
        [NewEmailConfirmedDate],
        [LockedDate],
        [RemovalDate],
        [PendingChange],
        [PendingReason],
        [PendingRole],
        [PendingEmail],
        [PendingLeavesAt],
        [PendingRequestedDate],
        [PendingExpirationDate],
        [PendingNotified],
        [NotifiedState],
        [CreationDate],
        [RevisionDate],
        [LeavingEmailsOff],
        [LeavingEmailDays],
        [LeavingEmailLeavesAt]
    )
    VALUES
    (
        @Id,
        @PartnerBusinessId,
        @ExternalId,
        @Revision,
        @RequestHash,
        @Type,
        @Name,
        @Email,
        @WorkVault,
        @Role,
        @RoleApproved,
        @Status,
        @LeavesAt,
        @SharedVaults,
        @OrganizationUserId,
        @NewEmail,
        @NewEmailRequestedDate,
        @NewEmailConfirmedDate,
        @LockedDate,
        @RemovalDate,
        @PendingChange,
        @PendingReason,
        @PendingRole,
        @PendingEmail,
        @PendingLeavesAt,
        @PendingRequestedDate,
        @PendingExpirationDate,
        @PendingNotified,
        @NotifiedState,
        @CreationDate,
        @RevisionDate,
        @LeavingEmailsOff,
        @LeavingEmailDays,
        @LeavingEmailLeavesAt
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_Update]
    @Id                    UNIQUEIDENTIFIER,
    @PartnerBusinessId     UNIQUEIDENTIFIER,
    @ExternalId            NVARCHAR(64),
    @Revision              BIGINT,
    @RequestHash           NVARCHAR(64),
    @Type                  TINYINT,
    @Name                  NVARCHAR(200),
    @Email                 NVARCHAR(256),
    @WorkVault             BIT,
    @Role                  TINYINT,
    @RoleApproved          BIT,
    @Status                TINYINT,
    @LeavesAt              DATETIME2(7) = NULL,
    @SharedVaults          NVARCHAR(MAX),
    @OrganizationUserId    UNIQUEIDENTIFIER = NULL,
    @NewEmail              NVARCHAR(256) = NULL,
    @NewEmailRequestedDate DATETIME2(7) = NULL,
    @NewEmailConfirmedDate DATETIME2(7) = NULL,
    @LockedDate            DATETIME2(7) = NULL,
    @RemovalDate           DATETIME2(7) = NULL,
    @PendingChange         TINYINT = NULL,
    @PendingReason         TINYINT = NULL,
    @PendingRole           TINYINT = NULL,
    @PendingEmail          NVARCHAR(256) = NULL,
    @PendingLeavesAt       DATETIME2(7) = NULL,
    @PendingRequestedDate  DATETIME2(7) = NULL,
    @PendingExpirationDate DATETIME2(7) = NULL,
    @PendingNotified       BIT,
    @NotifiedState         NVARCHAR(64),
    @CreationDate          DATETIME2(7),
    @RevisionDate          DATETIME2(7),
    @LeavingEmailsOff      BIT = 0,
    @LeavingEmailDays      INT = NULL,
    @LeavingEmailLeavesAt  DATETIME2(7) = NULL
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerMember]
    SET
        [PartnerBusinessId] = @PartnerBusinessId,
        [ExternalId] = @ExternalId,
        [Revision] = @Revision,
        [RequestHash] = @RequestHash,
        [Type] = @Type,
        [Name] = @Name,
        [Email] = @Email,
        [WorkVault] = @WorkVault,
        [Role] = @Role,
        [RoleApproved] = @RoleApproved,
        [Status] = @Status,
        [LeavesAt] = @LeavesAt,
        [SharedVaults] = @SharedVaults,
        [OrganizationUserId] = @OrganizationUserId,
        [NewEmail] = @NewEmail,
        [NewEmailRequestedDate] = @NewEmailRequestedDate,
        [NewEmailConfirmedDate] = @NewEmailConfirmedDate,
        [LockedDate] = @LockedDate,
        [RemovalDate] = @RemovalDate,
        [PendingChange] = @PendingChange,
        [PendingReason] = @PendingReason,
        [PendingRole] = @PendingRole,
        [PendingEmail] = @PendingEmail,
        [PendingLeavesAt] = @PendingLeavesAt,
        [PendingRequestedDate] = @PendingRequestedDate,
        [PendingExpirationDate] = @PendingExpirationDate,
        [PendingNotified] = @PendingNotified,
        [NotifiedState] = @NotifiedState,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate,
        [LeavingEmailsOff] = @LeavingEmailsOff,
        [LeavingEmailDays] = @LeavingEmailDays,
        [LeavingEmailLeavesAt] = @LeavingEmailLeavesAt
    WHERE
        [Id] = @Id
END
GO

EXECUTE sp_refreshsqlmodule N'[dbo].[PartnerMember_ReadByExternalId]'
GO

EXECUTE sp_refreshsqlmodule N'[dbo].[PartnerMember_ReadById]'
GO

EXECUTE sp_refreshsqlmodule N'[dbo].[PartnerMember_ReadManyByPartnerBusinessId]'
GO
