IF OBJECT_ID('[dbo].[PartnerBusiness]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerBusiness]
    (
        [Id]                         UNIQUEIDENTIFIER NOT NULL,
        [ExternalId]                 NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [OrganizationId]             UNIQUEIDENTIFIER NOT NULL,
        [Revision]                   BIGINT NOT NULL,
        [RequestHash]                NVARCHAR(64) NOT NULL,
        [Name]                       NVARCHAR(50) NOT NULL,
        [Status]                     TINYINT NOT NULL,
        [Seats]                      INT NOT NULL,
        [StudentSeats]               INT NOT NULL,
        [FamilyOffer]                TINYINT NOT NULL,
        [EmailDomains]               NVARCHAR(MAX) NOT NULL,
        [FirstOwnerStaffId]          NVARCHAR(64) NULL,
        [FirstOwnerEmail]            NVARCHAR(256) NULL,
        [PendingClose]               BIT NOT NULL,
        [PendingDomains]             NVARCHAR(MAX) NULL,
        [PendingRequestedDate]       DATETIME2(7) NULL,
        [PendingExpirationDate]      DATETIME2(7) NULL,
        [PendingNotified]            BIT NOT NULL,
        [ClosedDate]                 DATETIME2(7) NULL,
        [NotifiedState]              NVARCHAR(64) NOT NULL,
        [CreationDate]               DATETIME2(7) NOT NULL,
        [RevisionDate]               DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerBusiness] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerBusiness_ExternalId]
        ON [dbo].[PartnerBusiness]([ExternalId] ASC);

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerBusiness_OrganizationId]
        ON [dbo].[PartnerBusiness]([OrganizationId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerBusinessView]
AS
SELECT
    *
FROM
    [dbo].[PartnerBusiness]
GO

IF OBJECT_ID('[dbo].[PartnerMember]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerMember]
    (
        [Id]                    UNIQUEIDENTIFIER NOT NULL,
        [PartnerBusinessId]     UNIQUEIDENTIFIER NOT NULL,
        [ExternalId]            NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [Revision]              BIGINT NOT NULL,
        [RequestHash]           NVARCHAR(64) NOT NULL,
        [Type]                  TINYINT NOT NULL,
        [Name]                  NVARCHAR(200) NOT NULL,
        [Email]                 NVARCHAR(256) NOT NULL,
        [WorkVault]             BIT NOT NULL,
        [Role]                  TINYINT NOT NULL,
        [RoleApproved]          BIT NOT NULL,
        [Status]                TINYINT NOT NULL,
        [LeavesAt]              DATETIME2(7) NULL,
        [SharedVaults]          NVARCHAR(MAX) NOT NULL,
        [OrganizationUserId]    UNIQUEIDENTIFIER NULL,
        [NewEmail]              NVARCHAR(256) NULL,
        [NewEmailRequestedDate] DATETIME2(7) NULL,
        [NewEmailConfirmedDate] DATETIME2(7) NULL,
        [LockedDate]            DATETIME2(7) NULL,
        [RemovalDate]           DATETIME2(7) NULL,
        [PendingChange]         TINYINT NULL,
        [PendingReason]         TINYINT NULL,
        [PendingRole]           TINYINT NULL,
        [PendingEmail]          NVARCHAR(256) NULL,
        [PendingLeavesAt]       DATETIME2(7) NULL,
        [PendingRequestedDate]  DATETIME2(7) NULL,
        [PendingExpirationDate] DATETIME2(7) NULL,
        [PendingNotified]       BIT NOT NULL,
        [NotifiedState]         NVARCHAR(64) NOT NULL,
        [CreationDate]          DATETIME2(7) NOT NULL,
        [RevisionDate]          DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerMember] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_PartnerMember_PartnerBusiness] FOREIGN KEY ([PartnerBusinessId]) REFERENCES [dbo].[PartnerBusiness] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerMember_PartnerBusinessId_ExternalId]
        ON [dbo].[PartnerMember]([PartnerBusinessId] ASC, [ExternalId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerMemberView]
AS
SELECT
    *
FROM
    [dbo].[PartnerMember]
GO

IF OBJECT_ID('[dbo].[PartnerSharedVault]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerSharedVault]
    (
        [Id]              UNIQUEIDENTIFIER NOT NULL,
        [CollectionId]    UNIQUEIDENTIFIER NOT NULL,
        [Name]            NVARCHAR(200) NOT NULL,
        [CanEdit]         BIT NOT NULL,
        [StudentsAllowed] BIT NOT NULL,
        [CreationDate]    DATETIME2(7) NOT NULL,
        [RevisionDate]    DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerSharedVault] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_PartnerSharedVault_Collection] FOREIGN KEY ([CollectionId]) REFERENCES [dbo].[Collection] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerSharedVault_CollectionId]
        ON [dbo].[PartnerSharedVault]([CollectionId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerSharedVaultView]
AS
SELECT
    *
FROM
    [dbo].[PartnerSharedVault]
GO

IF OBJECT_ID('[dbo].[PartnerDomainConfirmation]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerDomainConfirmation]
    (
        [Id]                UNIQUEIDENTIFIER NOT NULL,
        [PartnerBusinessId] UNIQUEIDENTIFIER NOT NULL,
        [DomainName]        NVARCHAR(255) NOT NULL,
        [ConfirmedBy]       NVARCHAR(256) NOT NULL,
        [CreationDate]      DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerDomainConfirmation] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_PartnerDomainConfirmation_PartnerBusiness] FOREIGN KEY ([PartnerBusinessId]) REFERENCES [dbo].[PartnerBusiness] ([Id]) ON DELETE CASCADE
    );

    CREATE NONCLUSTERED INDEX [IX_PartnerDomainConfirmation_PartnerBusinessId]
        ON [dbo].[PartnerDomainConfirmation]([PartnerBusinessId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerDomainConfirmationView]
AS
SELECT
    *
FROM
    [dbo].[PartnerDomainConfirmation]
GO

IF OBJECT_ID('[dbo].[PartnerEvent]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerEvent]
    (
        [Id]                 UNIQUEIDENTIFIER NOT NULL,
        [BusinessExternalId] NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [MemberExternalId]   NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NULL,
        [Attempts]           INT NOT NULL,
        [NextAttemptDate]    DATETIME2(7) NOT NULL,
        [CreationDate]       DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerEvent] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE NONCLUSTERED INDEX [IX_PartnerEvent_NextAttemptDate]
        ON [dbo].[PartnerEvent]([NextAttemptDate] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerEventView]
AS
SELECT
    *
FROM
    [dbo].[PartnerEvent]
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_Create]
    @Id                         UNIQUEIDENTIFIER OUTPUT,
    @ExternalId                 NVARCHAR(64),
    @OrganizationId             UNIQUEIDENTIFIER,
    @Revision                   BIGINT,
    @RequestHash                NVARCHAR(64),
    @Name                       NVARCHAR(50),
    @Status                     TINYINT,
    @Seats                      INT,
    @StudentSeats               INT,
    @FamilyOffer                TINYINT,
    @EmailDomains               NVARCHAR(MAX),
    @FirstOwnerStaffId          NVARCHAR(64) = NULL,
    @FirstOwnerEmail            NVARCHAR(256) = NULL,
    @PendingClose               BIT,
    @PendingDomains             NVARCHAR(MAX) = NULL,
    @PendingRequestedDate       DATETIME2(7) = NULL,
    @PendingExpirationDate      DATETIME2(7) = NULL,
    @PendingNotified            BIT,
    @ClosedDate                 DATETIME2(7) = NULL,
    @NotifiedState              NVARCHAR(64),
    @CreationDate               DATETIME2(7),
    @RevisionDate               DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerBusiness]
    (
        [Id],
        [ExternalId],
        [OrganizationId],
        [Revision],
        [RequestHash],
        [Name],
        [Status],
        [Seats],
        [StudentSeats],
        [FamilyOffer],
        [EmailDomains],
        [FirstOwnerStaffId],
        [FirstOwnerEmail],
        [PendingClose],
        [PendingDomains],
        [PendingRequestedDate],
        [PendingExpirationDate],
        [PendingNotified],
        [ClosedDate],
        [NotifiedState],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @ExternalId,
        @OrganizationId,
        @Revision,
        @RequestHash,
        @Name,
        @Status,
        @Seats,
        @StudentSeats,
        @FamilyOffer,
        @EmailDomains,
        @FirstOwnerStaffId,
        @FirstOwnerEmail,
        @PendingClose,
        @PendingDomains,
        @PendingRequestedDate,
        @PendingExpirationDate,
        @PendingNotified,
        @ClosedDate,
        @NotifiedState,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_Update]
    @Id                         UNIQUEIDENTIFIER,
    @ExternalId                 NVARCHAR(64),
    @OrganizationId             UNIQUEIDENTIFIER,
    @Revision                   BIGINT,
    @RequestHash                NVARCHAR(64),
    @Name                       NVARCHAR(50),
    @Status                     TINYINT,
    @Seats                      INT,
    @StudentSeats               INT,
    @FamilyOffer                TINYINT,
    @EmailDomains               NVARCHAR(MAX),
    @FirstOwnerStaffId          NVARCHAR(64) = NULL,
    @FirstOwnerEmail            NVARCHAR(256) = NULL,
    @PendingClose               BIT,
    @PendingDomains             NVARCHAR(MAX) = NULL,
    @PendingRequestedDate       DATETIME2(7) = NULL,
    @PendingExpirationDate      DATETIME2(7) = NULL,
    @PendingNotified            BIT,
    @ClosedDate                 DATETIME2(7) = NULL,
    @NotifiedState              NVARCHAR(64),
    @CreationDate               DATETIME2(7),
    @RevisionDate               DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerBusiness]
    SET
        [ExternalId] = @ExternalId,
        [OrganizationId] = @OrganizationId,
        [Revision] = @Revision,
        [RequestHash] = @RequestHash,
        [Name] = @Name,
        [Status] = @Status,
        [Seats] = @Seats,
        [StudentSeats] = @StudentSeats,
        [FamilyOffer] = @FamilyOffer,
        [EmailDomains] = @EmailDomains,
        [FirstOwnerStaffId] = @FirstOwnerStaffId,
        [FirstOwnerEmail] = @FirstOwnerEmail,
        [PendingClose] = @PendingClose,
        [PendingDomains] = @PendingDomains,
        [PendingRequestedDate] = @PendingRequestedDate,
        [PendingExpirationDate] = @PendingExpirationDate,
        [PendingNotified] = @PendingNotified,
        [ClosedDate] = @ClosedDate,
        [NotifiedState] = @NotifiedState,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerBusiness]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_ReadByExternalId]
    @ExternalId NVARCHAR(64)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [ExternalId] = @ExternalId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
    WHERE
        [OrganizationId] = @OrganizationId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_ReadMany]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerBusinessView]
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerBusiness_ReadManyWaitingForDomain]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        B.*
    FROM
        [dbo].[PartnerBusinessView] B
    WHERE
        B.[FirstOwnerEmail] IS NOT NULL
        OR EXISTS (
            SELECT
                1
            FROM
                [dbo].[OrganizationDomain] D
            WHERE
                D.[OrganizationId] = B.[OrganizationId]
                AND D.[VerifiedDate] IS NULL
        )
END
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
    @RevisionDate          DATETIME2(7)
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
        [RevisionDate]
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
        @RevisionDate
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
    @RevisionDate          DATETIME2(7)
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
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerMember]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_ReadByExternalId]
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @ExternalId NVARCHAR(64)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
        AND [ExternalId] = @ExternalId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerMember_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerMemberView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerSharedVault_Create]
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
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerSharedVault_Update]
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
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerSharedVault_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerSharedVault]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerSharedVault_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerSharedVaultView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerSharedVault_ReadManyByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        V.*
    FROM
        [dbo].[PartnerSharedVaultView] V
    INNER JOIN
        [dbo].[Collection] C ON C.[Id] = V.[CollectionId]
    WHERE
        C.[OrganizationId] = @OrganizationId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerEvent_Create]
    @Id                 UNIQUEIDENTIFIER OUTPUT,
    @BusinessExternalId NVARCHAR(64),
    @MemberExternalId   NVARCHAR(64) = NULL,
    @Attempts           INT,
    @NextAttemptDate    DATETIME2(7),
    @CreationDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerEvent]
    (
        [Id],
        [BusinessExternalId],
        [MemberExternalId],
        [Attempts],
        [NextAttemptDate],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @BusinessExternalId,
        @MemberExternalId,
        @Attempts,
        @NextAttemptDate,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerEvent_Update]
    @Id                 UNIQUEIDENTIFIER,
    @BusinessExternalId NVARCHAR(64),
    @MemberExternalId   NVARCHAR(64) = NULL,
    @Attempts           INT,
    @NextAttemptDate    DATETIME2(7),
    @CreationDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerEvent]
    SET
        [BusinessExternalId] = @BusinessExternalId,
        [MemberExternalId] = @MemberExternalId,
        [Attempts] = @Attempts,
        [NextAttemptDate] = @NextAttemptDate,
        [CreationDate] = @CreationDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerEvent_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerEvent]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerEvent_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerEventView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerEvent_ReadManyDue]
    @Now   DATETIME2(7),
    @Limit INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT TOP (@Limit)
        *
    FROM
        [dbo].[PartnerEventView]
    WHERE
        [NextAttemptDate] <= @Now
    ORDER BY
        [NextAttemptDate],
        [Id]
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerDomainConfirmation_Create]
    @Id                UNIQUEIDENTIFIER,
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @DomainName        NVARCHAR(255),
    @ConfirmedBy       NVARCHAR(256),
    @CreationDate      DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerDomainConfirmation]
    (
        [Id],
        [PartnerBusinessId],
        [DomainName],
        [ConfirmedBy],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @PartnerBusinessId,
        @DomainName,
        @ConfirmedBy,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerDomainConfirmation_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerDomainConfirmationView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
    ORDER BY
        [CreationDate] ASC
END
GO
