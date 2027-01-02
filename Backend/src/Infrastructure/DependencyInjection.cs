using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using JasperFx;
using JasperFx.Events;
using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Events.Daemon;
using Marten.Schema;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Application.EventSourcing;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.AdministratorEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CardFlagEvents;
using SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CardTemplateEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterStatEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Domain.Events.EventPrintListEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ItemEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ItemTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.LarpEventEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NetworkEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.PlayerEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RarityEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RunningNumberEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SkillEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.TalentEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Infrastructure.News;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;
using Weasel.Core;

namespace SciFiLarpNetwork.Backend.Infrastructure;

public static class DependencyInjection
{
    /// <param name="environment">Decides who changes the database schema when <c>EventStore:SchemaChanges</c> does not.</param>
    public static IServiceCollection AddEventStore(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment) =>
        AddEventStore(services, configuration, EventStoreSettings.Read(configuration, environment));

    /// <summary>The same event store for the database program, which connects as the maintenance user.</summary>
    /// <param name="readPassword">Gives the password when the connection string holds none.</param>
    public static IServiceCollection AddEventStoreMaintenance(this IServiceCollection services, IConfiguration configuration,
        Func<string> readPassword) =>
        AddEventStore(services, configuration, EventStoreSettings.ReadMaintenance(configuration, readPassword))
            .AddSingleton<IEventStoreMaintenance, EventStoreMaintenance>();

    private static IServiceCollection AddEventStore(IServiceCollection services, IConfiguration configuration,
        EventStoreSettings settings)
    {
        services.TryAddSingleton(TimeProvider.System);
        var hostStartLog = new HostStartLog();
        services.AddSingleton(hostStartLog);
        // The message subscription logs failed live updates; AddLogging only adds what the host has not registered.
        services.AddLogging(hostStartLog.Filter);
        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddSingleton<AttributedSessionFactory>();
        services.AddSingleton<IAdministratorProvisioningService, AdministratorProvisioningService>();
        services.AddSingleton<IAdministratorSessionService, AdministratorSessionService>();
        services.AddSingleton<IAdministratorAccountService, AdministratorAccountService>();
        services.AddSingleton<ITalentService, TalentService>();
        services.AddSingleton<ICharacterCategoryService, CharacterCategoryService>();
        services.AddSingleton<ISkillService, SkillService>();
        services.AddSingleton<ICardFlagService, CardFlagService>();
        services.AddSingleton<INetworkService, NetworkService>();
        services.AddSingleton<INetworkBackgroundImageService, NetworkBackgroundImageService>();
        services.AddSingleton<IDeviceRegistrationService, DeviceRegistrationService>();
        services.AddSingleton<IDeviceAccessService, DeviceAccessService>();
        services.AddSingleton<IDeviceListService, DeviceListService>();
        services.AddSingleton<IRegistrationCodeService, RegistrationCodeService>();
        services.AddSingleton<IPlayerService, PlayerService>();
        services.AddSingleton<ICharacterService, CharacterService>();
        services.AddSingleton<ICharacterStatService, CharacterStatService>();
        services.AddSingleton<ICharacterSkillService, CharacterSkillService>();
        services.AddSingleton<ICharacterGameFlagService, CharacterGameFlagService>();
        AddGameSettings(services, GameSettingsStreams.WaitTimes);
        AddGameSettings(services, GameSettingsStreams.FailureUsesUpInputs);
        AddGameSettings(services, GameSettingsStreams.OpenToEveryone);
        AddGameSettings(services, GameSettingsStreams.Hacking);
        services.AddSingleton<ICharacterInboxService, CharacterInboxService>();
        services.AddSingleton<IHackingPlugService, HackingPlugService>();
        services.AddSingleton<IHackingPlugHistory, HackingPlugHistory>();
        services.AddSingleton<IHackingPlugUses, HackingPlugUses>();
        services.TryAddSingleton<IHackingPlugNotifications, NoHackingPlugNotifications>();
        services.AddSingleton<IPlugCardPrintService>(provider => new PlugCardPrintService(
            provider.GetRequiredService<AttributedSessionFactory>(),
            provider.GetRequiredService<IPlugCardRenderer>(),
            provider.GetRequiredKeyedService<ICardTemplateService<PlugCardDocument>>(CardTemplateKeys.Plug),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<PlugCardPrintService>>()));
        services.AddSingleton<IHackingLogService, HackingLogService>();
        services.TryAddSingleton<IHackingLogNotifications, NoHackingLogNotifications>();
        services.AddSingleton<HackingChallengeEnds>();
        services.AddSingleton<HackingChallengeStarts>();
        services.AddSingleton<IHackingChallengeService, HackingChallengeService>();
        services.AddSingleton<IConditionService, ConditionService>();
        services.AddSingleton<ICharacterConditionService, CharacterConditionService>();
        services.AddSingleton<ICharacterCardService, CharacterCardService>();
        services.AddSingleton<CardTemplateStore>();
        AddCardTemplates<CharacterCardDocument, ICharacterCardRenderer>(services, CardTemplateKind.Character,
            renderer => renderer.RenderAsync);
        AddCardTemplates<ItemCardDocument, IItemCardRenderer>(services, CardTemplateKind.Item, renderer => renderer.RenderAsync);
        AddCardTemplates<SubstanceCardDocument, ISubstanceCardRenderer>(services, CardTemplateKind.Ingredient,
            renderer => renderer.RenderAsync);
        AddCardTemplates<SubstanceCardDocument, ISubstanceCardRenderer>(services, CardTemplateKind.Substance,
            renderer => renderer.RenderAsync);
        AddCardTemplates<DatapadCardDocument, IDatapadCardRenderer>(services, CardTemplateKind.Datapad,
            renderer => renderer.RenderAsync);
        AddCardTemplates<AccessCardDocument, IAccessCardRenderer>(services, CardTemplateKind.Access,
            renderer => renderer.RenderAsync);
        AddCardTemplates<PlugCardDocument, IPlugCardRenderer>(services, CardTemplateKind.Plug,
            renderer => renderer.RenderAsync);
        services.AddSingleton<ILarpEventService, LarpEventService>();
        services.AddSingleton<ILarpEventDayService, LarpEventDayService>();
        services.AddSingleton<ILarpEventParticipantService, LarpEventParticipantService>();
        services.AddSingleton<ILarpEventCardService, LarpEventCardService>();
        services.AddSingleton<IAccessCardPrintService>(provider => new AccessCardPrintService(
            provider.GetRequiredService<AttributedSessionFactory>(),
            provider.GetRequiredService<IAccessCardRenderer>(),
            provider.GetRequiredKeyedService<ICardTemplateService<AccessCardDocument>>(CardTemplateKeys.Access),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<AccessCardPrintService>>()));
        services.AddSingleton<IAccessCodeService, AccessCodeService>();
        var gameDayEndsAt = GameDayClock.ReadEndsAt(configuration);
        services.AddSingleton<IGameDayClock>(provider =>
            new GameDayClock(provider.GetRequiredService<TimeProvider>(), gameDayEndsAt));
        services.AddHostedService(provider => new GameDayStartupLog(
            provider.GetRequiredService<IGameDayClock>(),
            provider.GetRequiredService<TimeProvider>(),
            gameDayEndsAt,
            provider.GetRequiredService<ILogger<GameDayStartupLog>>()));
        services.AddSingleton<SignInProofs>();
        services.AddSingleton<ICharacterSessionService, CharacterSessionService>();
        services.AddSingleton<HackingSessionEnds>();
        services.AddSingleton<BreachStarts>();
        services.AddSingleton<RemoteBreachStarts>();
        services.AddSingleton<INetworkBridgeService, NetworkBridgeService>();
        services.AddSingleton<IAlertDice, AlertDice>();
        services.AddSingleton<BreachAlertRolls>();
        services.AddSingleton<HackingContacts>();
        services.AddSingleton<IBreachAlertService, BreachAlertService>();
        services.AddSingleton<IChallengeTarget, TrackedHackerChallengeTarget>();
        services.AddSingleton<IHackingSessionService, HackingSessionService>();
        services.AddSingleton<IChallengeTarget, NetworkChallengeTarget>();
        services.AddSingleton<BreachNodeReader>();
        services.AddSingleton<BreachNodeOpenings>();
        services.AddSingleton<IBreachNodeService, BreachNodeService>();
        foreach (var kind in Enum.GetValues<BreachNodeKind>())
        {
            services.AddSingleton<IChallengeTarget>(provider => new NodeChallengeTarget(kind,
                provider.GetRequiredService<BreachNodeReader>(), provider.GetRequiredService<BreachNodeOpenings>()));
        }

        services.AddSingleton<BreachStorageReader>();
        services.AddSingleton<BreachItemOpenings>();
        services.AddSingleton<IBreachStorageService, BreachStorageService>();
        foreach (var kind in new[] { HackingTarget.PersonalFolder, HackingTarget.PersonalFile })
        {
            services.AddSingleton<IChallengeTarget>(provider => new StorageItemChallengeTarget(kind,
                provider.GetRequiredService<BreachStorageReader>(), provider.GetRequiredService<BreachItemOpenings>()));
        }

        services.AddSingleton<BreachStorageFiles>();
        services.AddSingleton<IBreachCopySource>(provider => provider.GetRequiredService<BreachStorageFiles>());
        services.AddSingleton<IBreachMediaSource>(provider => provider.GetRequiredService<BreachStorageFiles>());
        services.AddSingleton<BreachMessageReader>();
        services.AddSingleton<BreachMessageParties>();
        services.AddSingleton<IBreachInboxService, BreachInboxService>();
        services.AddSingleton<IChallengeTarget, MessageChallengeTarget>();
        services.AddSingleton<BreachInboxMessages>();
        services.AddSingleton<IBreachCopySource>(provider => provider.GetRequiredService<BreachInboxMessages>());
        services.AddSingleton<IBreachMediaSource>(provider => provider.GetRequiredService<BreachInboxMessages>());
        services.AddSingleton<BreachStoryRequests>();
        services.AddSingleton<IBreachNewsService, BreachNewsService>();
        services.AddSingleton<IChallengeTarget, NewsStoryChallengeTarget>();
        services.AddSingleton<PlantingStateReader>();
        services.AddSingleton<IBreachPlantingService, BreachPlantingService>();
        services.AddSingleton<IChallengeTarget, PlantedStoryChallengeTarget>();
        services.AddSingleton<IBreachMediaSource, BreachNewsMedia>();
        services.AddSingleton<IBreachMediaService, BreachMediaService>();
        services.AddSingleton<IBreachDatapadService, BreachDatapadService>();
        services.AddSingleton<IBreachCopyService, BreachCopyService>();
        services.AddSingleton<INetworkSignInService, NetworkSignInService>();
        services.AddSingleton<ISignInCredentialsService, SignInCredentialsService>();
        services.AddSingleton<ClientRequestStore>();
        services.AddSingleton<IContentBlockService, ContentBlockService>();
        services.AddSingleton<IContactListService, ContactListService>();
        services.AddSingleton<IContactCommandService, ContactCommandService>();
        services.AddSingleton<MessageSending>();
        services.AddSingleton<IMessageService, MessageService>();
        services.AddSingleton<IPlayerMessageService, PlayerMessageService>();
        services.AddSingleton<IMailboxService, MailboxService>();
        services.AddSingleton<IMailboxCommandService, MailboxCommandService>();
        services.AddSingleton<IInboxEncryptionService, InboxEncryptionService>();
        services.TryAddSingleton<IMessageNotifications, NoMessageNotifications>();
        services.TryAddSingleton<IPlayerNotifications, NoPlayerNotifications>();
        services.AddSingleton(new MediaFileStore(MediaRootPath(configuration)));
        services.AddSingleton<INewsStoryService, NewsStoryService>();
        services.AddSingleton<INewsFeedService, NewsFeedService>();
        services.AddSingleton<INewsStoryCheckService, NewsStoryCheckService>();
        services.AddSingleton(StreamLocks.FromConfiguration(configuration));
        services.AddSingleton<MediaReferences>();
        services.AddSingleton<IMediaUseCheck, NewsMediaUseCheck>();
        services.AddSingleton<IMediaUseCheck, DatapadMediaUseCheck>();
        services.AddSingleton<IMediaUseCheck, MessageMediaUseCheck>();
        services.AddSingleton<IMediaUseCheck, StorageMediaUseCheck>();
        services.AddSingleton<IEncryptionRequestService, EncryptionRequestService>();
        services.AddSingleton<StorageChanges>();
        services.AddSingleton<IStorageService, StorageService>();
        services.AddSingleton<IStorageCommandService, StorageCommandService>();
        services.AddSingleton<IStorageCopyService, StorageCopyService>();
        services.AddSingleton<ICharacterStorageService, CharacterStorageService>();
        services.AddSingleton<ICharacterStorageLevelService, CharacterStorageLevelService>();
        services.AddSingleton<IMediaLibraryService, MediaLibraryService>();
        services.AddSingleton<IItemTypeService, ItemTypeService>();
        services.AddSingleton<IRarityService, RarityService>();
        services.AddSingleton<IItemService, ItemService>();
        services.AddSingleton<IItemImageService, ItemImageService>();
        services.AddSingleton<IItemCopyService, ItemCopyService>();
        services.AddSingleton<IItemPrintService, ItemPrintService>();
        services.AddSingleton<ISubstanceTypeService, SubstanceTypeService>();
        services.AddSingleton<ISubstanceService, SubstanceService>();
        services.AddSingleton<ISubstanceImageService, SubstanceImageService>();
        services.AddSingleton<ISubstanceCopyService, SubstanceCopyService>();
        services.AddSingleton<ISubstancePrintService, SubstancePrintService>();
        services.AddSingleton<IDatapadService, DatapadService>();
        services.AddSingleton<DatapadChanges>();
        services.AddSingleton<IDatapadTreeService, DatapadTreeService>();
        services.AddSingleton<IDatapadRestoreService, DatapadRestoreService>();
        services.AddSingleton<IDatapadCopyService, DatapadCopyService>();
        services.AddSingleton<IDatapadPrintService, DatapadPrintService>();
        services.AddSingleton<WrongAccessCodeLimit>();
        services.AddSingleton<DatapadCodes>();
        services.AddSingleton<IDatapadReaderService, DatapadReaderService>();
        services.AddSingleton<IDatapadDeletionService, DatapadDeletionService>();
        services.AddSingleton<IDatapadHackingService, DatapadHackingService>();
        services.AddSingleton<IDatapadEncryptionService, DatapadEncryptionService>();
        foreach (var kind in new[] { HackingTarget.Datapad, HackingTarget.DatapadFolder, HackingTarget.DatapadFile })
        {
            services.AddSingleton<IChallengeTarget>(provider => new DatapadChallengeTarget(kind,
                provider.GetRequiredService<IGameDayClock>(), provider.GetRequiredService<TimeProvider>()));
        }

        services.AddSingleton<ICopyLookup, CopyLookup>();
        services.AddSingleton<ScannedCards>();
        services.AddSingleton<IIdentifiableCards, IdentifiableItemCards>();
        services.AddSingleton<IIdentifiableCards, IdentifiableSubstanceCards>();
        services.AddSingleton<ICardIdentificationService, CardIdentificationService>();
        services.AddSingleton<IMedicalAnalysisService, MedicalAnalysisService>();
        services.AddSingleton<IWorkbenchService, WorkbenchService>();
        services.AddSingleton<IWorkbenchProductService, WorkbenchProductService>();
        services.AddSingleton<ICharacterProductService, CharacterProductService>();
        services.TryAddSingleton<IWorkbenchProductNotifications, NoWorkbenchProductNotifications>();
        services.AddSingleton<IEventPrintListService, EventPrintListService>();
        services.AddSingleton<IEventPrintPartService, EventPrintPartService>();
        services.AddSingleton(settings);
        services.AddSingleton<IEventStoreSchema, EventStoreSchema>();
        services.AddHostedService<EventStoreSchemaInitializer>();
        services.AddSingleton<DeviceRegistrationBackfill>();
        services.AddHostedService(provider => provider.GetRequiredService<DeviceRegistrationBackfill>());
        services.AddSingleton<DatapadRemovalBackfill>();
        services.AddHostedService(provider => provider.GetRequiredService<DatapadRemovalBackfill>());
        services.AddSingleton<ClientRequestCleanup>();
        services.AddHostedService(provider => provider.GetRequiredService<ClientRequestCleanup>());
        services.AddSingleton(provider => new HackingChallengeSweep(
            provider.GetRequiredService<HackingChallengeEnds>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<HackingChallengeSweep>>()));
        services.AddHostedService(provider => provider.GetRequiredService<HackingChallengeSweep>());
        services.AddSingleton(provider => new HackingSessionSweep(
            provider.GetRequiredService<HackingSessionEnds>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<HackingSessionSweep>>()));
        services.AddHostedService(provider => provider.GetRequiredService<HackingSessionSweep>());
        services.AddMarten(options =>
        {
            options.Connection(settings.ConnectionString);
            options.AutoCreateSchemaObjects = settings.SchemaChanges == SchemaChanges.Automatic
                ? AutoCreate.CreateOrUpdate
                : AutoCreate.None;

            // No projection names these documents, and the schema gets tables only for the documents Marten knows here.
            options.RegisterDocumentTypes(
            [
                typeof(CardTemplateContentDocument),
                typeof(ConditionSampleCodeDocument),
                typeof(HackerDayTimeDocument),
                typeof(HackingContactDocument),
                typeof(ItemImageFileDocument),
                typeof(NetworkImageFileDocument),
                typeof(SubstanceImageFileDocument)
            ]);
            options.Events.StreamIdentity = StreamIdentity.AsGuid;
            options.Events.MetadataConfig.EnableAll();
            options.Events.MetadataConfig.UserNameEnabled = true;
            options.Events.AppendMode = EventAppendMode.Rich;

            options.Events.AddEventType<AccountCreated>();
            options.Events.AddEventType<AccountPasswordChanged>();
            options.Events.AddEventType<AccountRoleChanged>();
            options.Events.AddEventType<BootstrapCredentialIssued>();
            options.Events.AddEventType<RecoveryCredentialIssued>();
            options.Events.AddEventType<GrantConsumed>();
            options.Events.AddEventType<SessionCreated>();
            options.Events.AddEventType<SessionRevoked>();
            options.Events.AddEventType<AuditEventLogged>();
            options.Events.AddEventType<AccountAuthorityUsed>();
            options.Events.AddEventType<AdministratorRosterChanged>();

            // Sign-in and session validation query these documents, so they are updated in the same
            // transaction as the appended events (Marten "Projections" docs, ProjectionLifecycle).
            options.Projections.Add<AdministratorAccountProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<AdministratorSessionProjection>(ProjectionLifecycle.Inline);

            // Commands only reach grants and the roster through FetchForWriting, which folds events the
            // daemon has not applied yet onto the stored snapshot; nothing in production reads the audit.
            options.Projections.Add<AdministratorGrantProjection>(ProjectionLifecycle.Async);
            options.Projections.Add<AdministratorAuditProjection>(ProjectionLifecycle.Async);
            options.Projections.Add<AdministratorRosterProjection>(ProjectionLifecycle.Async);

            options.Schema.For<AdministratorAccountDocument>()
                .UniqueIndex(UniqueIndexType.Computed, account => account.NormalizedUserName);

            // Game flags are persisted by name so stored events stay readable if enum members are reordered.
            options.UseSystemTextJsonForSerialization(enumStorage: EnumStorage.AsString);

            options.Events.AddEventType<TalentCreated>();
            options.Events.AddEventType<TalentDetailsChanged>();
            options.Events.AddEventType<TalentPrerequisitesChanged>();
            options.Events.AddEventType<TalentArchived>();
            options.Events.AddEventType<TalentUnarchived>();
            options.Events.AddEventType<SkillCreated>();
            options.Events.AddEventType<SkillDetailsChanged>();
            options.Events.AddEventType<SkillTalentsChanged>();
            options.Events.AddEventType<SkillGameFlagsChanged>();
            options.Events.AddEventType<SkillCardFlagsChanged>();
            options.Events.AddEventType<SkillPrerequisitesChanged>();
            options.Events.AddEventType<SkillArchived>();
            options.Events.AddEventType<SkillUnarchived>();
            options.Events.AddEventType<CardFlagDefined>();
            options.Events.AddEventType<PrerequisiteGraphChanged>();

            // Skill commands query these write models (unique names, archived talents, prerequisite loops),
            // so they are updated in the same transaction as the events.
            options.Projections.Add<TalentProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<SkillProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<CardFlagProjection>(ProjectionLifecycle.Inline);

            // Only a FetchForWriting concurrency lock: the snapshot can lag behind the events.
            options.Projections.Add<PrerequisiteGraphProjection>(ProjectionLifecycle.Async);

            options.Schema.For<TalentDocument>()
                .UniqueIndex(UniqueIndexType.Computed, talent => talent.NormalizedName);
            options.Schema.For<SkillDocument>()
                .UniqueIndex(UniqueIndexType.Computed, skill => skill.NormalizedName);
            options.Schema.For<CardFlagDocument>()
                .UniqueIndex(UniqueIndexType.Computed, cardFlag => cardFlag.NormalizedName);

            options.Events.AddEventType<WaitTimesSaved>();
            options.Events.AddEventType<FailureUsesUpInputsSaved>();
            options.Events.AddEventType<OpenToEveryoneSaved>();
            options.Events.AddEventType<HackingSettingsSaved>();

            // Every player request that needs a game flag reads the open features, so a change applies at once, and the
            // screen shows a section right after it is saved.
            options.Projections.Add<WaitTimesProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<FailureUsesUpInputsProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<OpenToEveryoneProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<HackingSettingsProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<SpeciesCreated>();
            options.Events.AddEventType<SpeciesDetailsChanged>();
            options.Events.AddEventType<SpeciesArchived>();
            options.Events.AddEventType<SpeciesUnarchived>();
            options.Events.AddEventType<CharacterTypeCreated>();
            options.Events.AddEventType<CharacterTypeDetailsChanged>();
            options.Events.AddEventType<CharacterTypeArchived>();
            options.Events.AddEventType<CharacterTypeUnarchived>();

            // Species and character-type commands, and character commands that type a name, query this write model
            // (unique names per list, archived entries).
            options.Projections.Add<CharacterCategoryProjection>(ProjectionLifecycle.Inline);

            // One call with both members makes one composite index: names are unique within each list.
            options.Schema.For<CharacterCategoryDocument>()
                .UniqueIndex(UniqueIndexType.Computed, entry => entry.List, entry => entry.NormalizedName);

            options.Events.AddEventType<NetworkCreated>();
            options.Events.AddEventType<NetworkDetailsChanged>();
            options.Events.AddEventType<NetworkBackgroundImageSet>();
            options.Events.AddEventType<NetworkBackgroundImageRemoved>();
            options.Events.AddEventType<NetworkEnabled>();
            options.Events.AddEventType<NetworkDisabled>();
            options.Events.AddEventType<NetworkMadeDefault>();
            options.Events.AddEventType<NetworkDefaultCleared>();
            options.Events.AddEventType<DefaultNetworkChosen>();
            options.Events.AddEventType<DefaultNetworkInboxOpened>();

            // Network commands query this write model (unique names and codes, the current default).
            options.Projections.Add<NetworkProjection>(ProjectionLifecycle.Inline);

            // Only a FetchForWriting concurrency lock: the snapshot can lag behind the events.
            options.Projections.Add<NetworkDefaultProjection>(ProjectionLifecycle.Async);

            // Two calls create two separate unique indexes; one call with both members would make one composite index.
            options.Schema.For<NetworkDocument>()
                .UniqueIndex(UniqueIndexType.Computed, network => network.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, network => network.Code);

            options.Events.AddEventType<DeviceRegistered>();
            options.Events.AddEventType<DeviceNetworksChanged>();
            options.Events.AddEventType<DeviceUnregistered>();

            // Device commands query this write model (unique names); unregistering deletes the document.
            options.Projections.Add<DeviceProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<DeviceDocument>()
                .UniqueIndex(UniqueIndexType.Computed, device => device.NormalizedName);

            // The device check finds a device by the hash of its secret.
            options.Schema.For<DeviceSecretDocument>()
                .UniqueIndex(UniqueIndexType.Computed, secret => secret.SecretHash);

            options.Events.AddEventType<RegistrationCodeIssued>();
            options.Events.AddEventType<RegistrationCodeUsed>();
            options.Events.AddEventType<RegistrationCodeCancelled>();

            // Registering a device reads this write model to find the code's networks and state.
            options.Projections.Add<RegistrationCodeProjection>(ProjectionLifecycle.Inline);

            // Registering a device finds the code by the hash of its text.
            options.Schema.For<RegistrationCodeSecretDocument>()
                .UniqueIndex(UniqueIndexType.Computed, secret => secret.CodeHash);

            options.Events.AddEventType<AccessCodeIssued>();

            // Printing fetches these streams for writing; finding a code's holder reads this document.
            options.Projections.Add<AccessCodeProjection>(ProjectionLifecycle.Inline);

            // Finding a code's holder looks the code up by the hash of its text.
            options.Schema.For<AccessCodeSecretDocument>()
                .UniqueIndex(UniqueIndexType.Computed, secret => secret.CodeHash);

            options.Events.AddEventType<CharacterSessionStarted>();
            options.Events.AddEventType<RemoteBreachOpened>();
            options.Events.AddEventType<CharacterSessionEnded>();

            // Every player request finds its session by token hash, and signing in finds the device's sessions to end them.
            options.Projections.Add<CharacterSessionProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<CharacterSessionDocument>()
                .UniqueIndex(UniqueIndexType.Computed, session => session.TokenHash)
                .Index(session => session.DeviceId);

            options.Events.AddEventType<HackingSessionStarted>();
            options.Events.AddEventType<HackingSessionBreached>();
            options.Events.AddEventType<HackingSessionEnded>();
            options.Events.AddEventType<BreachStarted>();
            options.Events.AddEventType<BreachEnded>();
            options.Events.AddEventType<BreachDatapadChosen>();
            options.Events.AddEventType<BreachNodeOpened>();
            options.Events.AddEventType<BreachItemOpened>();
            options.Events.AddEventType<BreachItemOpenedAgain>();
            options.Events.AddEventType<BreachFileDecoded>();
            options.Events.AddEventType<BreachItemCopied>();
            options.Events.AddEventType<BreachStoryOpened>();
            options.Events.AddEventType<BreachStoryChanged>();
            options.Events.AddEventType<BreachPlantingWon>();
            options.Events.AddEventType<BreachStoryPlanted>();

            // Every request of a hacker finds its session by token hash, and then reads whether its breach is open. Remote
            // breaches have no token, and the index lets any number of them have none.
            options.Projections.Add<HackingSessionProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<BreachProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<HackingSessionDocument>()
                .UniqueIndex(UniqueIndexType.Computed, session => session.TokenHash!)
                .Index(session => session.DeviceId);

            options.Events.AddEventType<BreachAlertRaised>();
            options.Events.AddEventType<BreachAlertSeen>();
            options.Events.AddEventType<HackedThingFound>();
            options.Events.AddEventType<HackOriginFound>();

            // A roll finds who has an alert for the breach already, and a won challenge finds what nobody has found yet.
            options.Projections.Add<BreachAlertProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<HackerDayFindingsProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<BreachAlertDocument>()
                .Index(alert => alert.BreachId)
                .Index(alert => alert.DefenderId);

            options.Events.AddEventType<RunningNumberIssued>();
            options.Events.AddEventType<PlayerRegistered>();
            options.Events.AddEventType<PlayerDetailsChanged>();
            options.Events.AddEventType<PlayerDeactivated>();
            options.Events.AddEventType<PlayerActivated>();
            options.Events.AddEventType<PlayerArchived>();
            options.Events.AddEventType<PlayerUnarchived>();
            options.Events.AddEventType<PlayerCharacterActivated>();
            options.Events.AddEventType<CharacterCreated>();
            options.Events.AddEventType<CharacterDetailsChanged>();
            options.Events.AddEventType<CharacterSpeciesChanged>();
            options.Events.AddEventType<CharacterTypeChanged>();
            options.Events.AddEventType<CharacterBaselinesUpdated>();
            options.Events.AddEventType<CharacterExperienceChanged>();
            options.Events.AddEventType<CharacterKindChanged>();
            options.Events.AddEventType<CharacterNetworksChanged>();
            options.Events.AddEventType<CharacterInboxesChanged>();
            options.Events.AddEventType<CharacterStatusChanged>();
            options.Events.AddEventType<CharacterStatValuesChanged>();
            options.Events.AddEventType<CharacterSkillsChanged>();
            options.Events.AddEventType<CharacterConditionAssigned>();
            options.Events.AddEventType<CharacterConditionRemoved>();
            options.Events.AddEventType<CharacterQrIdentifierRegenerated>();
            options.Events.AddEventType<CharacterCredentialsCreated>();
            options.Events.AddEventType<CharacterCredentialsRemoved>();
            options.Events.AddEventType<CharacterArchived>();
            options.Events.AddEventType<CharacterUnarchived>();
            options.Events.AddEventType<CharacterStatDefined>();
            options.Events.AddEventType<CharacterStatRenamed>();
            options.Events.AddEventType<CharacterStatArchived>();
            options.Events.AddEventType<CharacterStatUnarchived>();

            // Running numbers are only read through FetchForWriting, which folds unapplied events onto the snapshot.
            options.Projections.Add<RunningNumberProjection>(ProjectionLifecycle.Async);

            // Player and character commands query these write models (player status, unique numbers,
            // stat names and QR identifiers).
            options.Projections.Add<PlayerProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<CharacterProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<CharacterStatProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<PlayerDocument>()
                .UniqueIndex(UniqueIndexType.Computed, player => player.Number);
            options.Schema.For<CharacterDocument>()
                .UniqueIndex(UniqueIndexType.Computed, character => character.Number)
                .UniqueIndex(UniqueIndexType.Computed, character => character.QrIdentifier);
            options.Schema.For<CharacterStatDocument>()
                .UniqueIndex(UniqueIndexType.Computed, stat => stat.NormalizedName);

            // Signing in finds the credentials by username, which is unique among all characters.
            options.Schema.For<CharacterPasswordDocument>()
                .UniqueIndex(UniqueIndexType.Computed, secret => secret.NormalizedUserName);

            options.Events.AddEventType<InboxOpened>();
            options.Events.AddEventType<InboxClosed>();
            options.Events.AddEventType<InboxReopened>();
            options.Events.AddEventType<InboxRenamed>();
            options.Events.AddEventType<InboxProtectionLevelChanged>();

            // Character and network commands query this write model (unique names per network, a character's inboxes,
            // the open inboxes of a network).
            options.Projections.Add<InboxProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<InboxDocument>()
                .UniqueIndex(UniqueIndexType.Computed, inbox => inbox.NetworkName)
                .Index(inbox => inbox.CharacterId)
                .Index(inbox => inbox.NetworkId);

            options.Events.AddEventType<ContactAdded>();
            options.Events.AddEventType<ContactEdited>();
            options.Events.AddEventType<ContactRemoved>();
            options.Events.AddEventType<ContactLinked>();

            // Contact commands decide on this write model (the limit, used addresses, a contact's version), and the list
            // shows a change right after it is saved.
            options.Projections.Add<ContactListProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<StorageCreated>();
            options.Events.AddEventType<StorageFolderAdded>();
            options.Events.AddEventType<StorageFolderRenamed>();
            options.Events.AddEventType<StorageItemMoved>();
            options.Events.AddEventType<StorageFolderRemoved>();
            options.Events.AddEventType<StorageFileAdded>();
            options.Events.AddEventType<StorageFileEdited>();
            options.Events.AddEventType<StorageFileRemoved>();
            options.Events.AddEventType<StorageItemEncrypted>();
            options.Events.AddEventType<StorageProtectionLevelChanged>();

            // Storage commands decide on this write model (the tree, an item's version, media in use), the tree shows a
            // change right after it is saved, Make default finds the Storages that hold something on a network, and the
            // Management application lists a character's Storages. The character search finds a Storage by its label, and
            // one label names one Storage, so its random identifier is unique.
            options.Projections.Add<StorageProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<StorageDocument>()
                .Index(storage => storage.NetworkId)
                .Index(storage => storage.CharacterId)
                .UniqueIndex(UniqueIndexType.Computed, storage => storage.StorageId);

            options.Events.AddEventType<EncryptionRequested>();
            options.Events.AddEventType<EncryptionRequestOpened>();
            options.Events.AddEventType<EncryptionRequestApproved>();
            options.Events.AddEventType<EncryptionRequestUsed>();
            options.Events.AddEventType<EncryptionRequestCancelled>();

            // Helpers and owners decide on this write model, and the owner's device reads an approval right after it. One code
            // names one request.
            options.Projections.Add<EncryptionRequestProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<EncryptionRequestDocument>()
                .UniqueIndex(UniqueIndexType.Computed, request => request.Code);

            // An encryption is checked right after its game started.
            options.Events.AddEventType<DatapadEncryptionStarted>();
            options.Projections.Add<DatapadEncryptionGameProjection>(ProjectionLifecycle.Inline);

            // The daily clean-up deletes by age.
            options.Schema.For<ClientRequestDocument>().Index(request => request.SavedAtUtc);

            options.Events.AddEventType<ConditionCreated>();
            options.Events.AddEventType<ConditionDetailsChanged>();
            options.Events.AddEventType<ConditionSampleCodeAdded>();
            options.Events.AddEventType<ConditionSampleCodeRemoved>();
            options.Events.AddEventType<ConditionArchived>();
            options.Events.AddEventType<ConditionUnarchived>();

            // Condition commands query this write model (unique names), assigning reads whether a condition is archived,
            // and lists show a change right after it is saved.
            options.Projections.Add<ConditionProjection>(ProjectionLifecycle.Inline);

            // In the same transaction as the event, so two conditions saved at the same moment never both get one code.
            options.Projections.Add<ConditionSampleCodeProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<ConditionDocument>()
                .UniqueIndex(UniqueIndexType.Computed, condition => condition.NormalizedName);

            options.Events.AddEventType<HackingPlugCreated>();
            options.Events.AddEventType<HackingPlugDetailsChanged>();
            options.Events.AddEventType<HackingPlugCodeRegenerated>();
            options.Events.AddEventType<HackingPlugUsed>();
            options.Events.AddEventType<HackingPlugArchived>();
            options.Events.AddEventType<HackingPlugUnarchived>();

            // Plug commands query this write model (unique names), and lists show a change right after it is saved.
            options.Projections.Add<HackingPlugProjection>(ProjectionLifecycle.Inline);

            // A game master who sees the remaining uses drop finds the use in the history at once.
            options.Projections.Add<HackingPlugUseProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<HackingPlugDocument>()
                .UniqueIndex(UniqueIndexType.Computed, plug => plug.NormalizedName);

            options.Schema.For<HackingPlugUseDocument>().Index(use => use.PlugId).Index(use => use.CharacterId);

            // Starting a challenge finds the plug by the hash of its code.
            options.Schema.For<HackingPlugSecretDocument>()
                .UniqueIndex(UniqueIndexType.Computed, secret => secret.CodeHash);

            options.Events.AddEventType<HackingChallengeStarted>();
            options.Events.AddEventType<HackingChallengeKeysPlayed>();
            options.Events.AddEventType<HackingChallengeEnded>();

            // Every group of keys decides on the character's latest challenge, and its answer is read right after it.
            options.Projections.Add<HackingChallengeProjection>(ProjectionLifecycle.Inline);

            // A client that reloads when HackingLogSubscription announces an entry always finds it.
            options.Projections.Add<HackingLogProjection>(ProjectionLifecycle.Inline);

            // Every page is ordered by time, and most are limited to the days of one event.
            options.Schema.For<HackingLogEntryDocument>()
                .Index(entry => entry.OccurredAtUtc)
                .Index(entry => entry.ListedUnderUtc);

            options.Events.AddEventType<MedicalAnalysisStarted>();
            options.Events.AddEventType<MedicalAnalysisStopped>();

            // A start decides on the character's latest analysis and recent starts, and its answer is read right after it.
            options.Projections.Add<MedicalAnalysisProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<CardIdentificationStarted>();
            options.Events.AddEventType<CardIdentificationStopped>();

            // A start replaces the character's latest identification, and its answer is read right after it.
            options.Projections.Add<CardIdentificationProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<WorkbenchAttemptStarted>();
            options.Events.AddEventType<WorkbenchAttemptCancelled>();
            options.Events.AddEventType<WorkbenchAttemptCompleted>();
            options.Events.AddEventType<WorkbenchProductMade>();
            options.Events.AddEventType<WorkbenchProductPrinted>();
            options.Events.AddEventType<WorkbenchProductHandedOver>();
            options.Events.AddEventType<WorkbenchProductCancelled>();

            // Workbench commands decide on the character's latest attempt, and a client that reloads when
            // WorkbenchProductSubscription announces a change always finds it.
            options.Projections.Add<WorkbenchBenchProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<WorkbenchAttemptProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<WorkbenchProductProjection>(ProjectionLifecycle.Inline);

            // PostgreSQL never counts two missing values as equal, so only products still to collect need their own code.
            options.Schema.For<WorkbenchProductDocument>()
                .UniqueIndex(UniqueIndexType.Computed, product => product.OpenPickupCode!)
                .Index(product => product.CharacterId);

            options.Events.AddEventType<CardTemplateUploaded>();
            options.Events.AddEventType<CardTemplateReset>();

            // Template commands decide on the current template, and printing reads it right after a change.
            options.Projections.Add<CardTemplateProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<LarpEventCreated>();
            options.Events.AddEventType<LarpEventDetailsChanged>();
            options.Events.AddEventType<LarpEventDayAdded>();
            options.Events.AddEventType<LarpEventDayChanged>();
            options.Events.AddEventType<LarpEventDayRemoved>();
            options.Events.AddEventType<LarpEventClosed>();
            options.Events.AddEventType<LarpEventReopened>();
            options.Events.AddEventType<LarpEventArchived>();
            options.Events.AddEventType<LarpEventUnarchived>();
            options.Events.AddEventType<ParticipantRegistered>();
            options.Events.AddEventType<ParticipantUnregistered>();
            options.Events.AddEventType<ParticipantExperienceChanged>();
            options.Events.AddEventType<ClosingExperienceAwarded>();

            // Event commands decide on this write model (open status, unique dates, registrations).
            options.Projections.Add<LarpEventProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<LarpEventDocument>()
                .UniqueIndex(UniqueIndexType.Computed, larpEvent => larpEvent.Number);

            options.Events.AddEventType<MessageSent>();
            options.Events.AddEventType<MessageOpened>();

            // Sending reads this write model (a repeated submission, the reply source), and the list and details
            // show a message right after it is sent. Live updates rely on it too: the document commits with the event,
            // so a client that reloads when MessageSentSubscription announces the event always finds the message.
            options.Projections.Add<MessageProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<MailboxMessageRead>();
            options.Events.AddEventType<MailboxMessageHidden>();

            // A player's mailbox shows a message, its read mark and its hiding right after they are saved. Marten advises
            // Async for multi-stream projections because overlapping updates of one document can overwrite each other;
            // here a sent message only creates entries, and each entry then changes only through its own inbox's mailbox
            // stream, whose marks are idempotent, so Inline is safe.
            options.Projections.Add<MailboxEntryProjection>(ProjectionLifecycle.Inline);
            options.Schema.For<MailboxEntryDocument>().Index(entry => entry.InboxId);

            options.Events.AddEventType<NewsStoryCreated>();
            options.Events.AddEventType<NewsStoryEdited>();
            options.Events.AddEventType<NewsStoryHacked>();
            options.Events.AddEventType<NewsStoryRestored>();
            options.Events.AddEventType<NewsStoryPlanted>();
            options.Events.AddEventType<PlantedStoryEnded>();
            options.Events.AddEventType<NewsStoryFlagged>();
            options.Events.AddEventType<NewsStoryFlagRemoved>();
            options.Events.AddEventType<NewsStoryChecked>();
            options.Events.AddEventType<NewsStoryRead>();
            options.Events.AddEventType<MediaUploaded>();
            options.Events.AddEventType<MediaReferenced>();
            options.Events.AddEventType<MediaRemoved>();

            // Saving reads these write models (a repeated submission, a version already read, media in use), and the lists
            // and details show a story, its read mark or a media item right after it is saved.
            options.Projections.Add<NewsStoryProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<NewsReadMarkProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<MediaProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<PrintCreated>();
            options.Events.AddEventType<CopyPrinted>();
            options.Events.AddEventType<CopyDeactivated>();
            options.Events.AddEventType<CopyReactivated>();

            // Printing reads a repeated print and copy changes read the copy, and copy lists show a print right after
            // it is saved.
            options.Projections.Add<CopyProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<PrintProjection>(ProjectionLifecycle.Inline);

            // Every catalog's copies share one table, and copy lists select a subject's copies.
            options.Schema.For<CopyDocument>().Index(copy => copy.SubjectId);

            options.Events.AddEventType<EventPrintEntrySet>();
            options.Events.AddEventType<EventPrintEntryRemoved>();

            // Print list changes decide on this write model (the entry to replace or remove), and the list shows a change
            // right after it is saved.
            options.Projections.Add<EventPrintListProjection>(ProjectionLifecycle.Inline);

            options.Events.AddEventType<ItemTypeCreated>();
            options.Events.AddEventType<ItemTypeRenamed>();
            options.Events.AddEventType<ItemTypeArchived>();
            options.Events.AddEventType<ItemTypeUnarchived>();
            options.Events.AddEventType<RarityCreated>();
            options.Events.AddEventType<RarityRenamed>();
            options.Events.AddEventType<RarityArchived>();
            options.Events.AddEventType<RarityUnarchived>();
            options.Events.AddEventType<RarityOrderChanged>();
            options.Events.AddEventType<ItemCreated>();
            options.Events.AddEventType<ItemDetailsChanged>();
            options.Events.AddEventType<ItemComponentsChanged>();
            options.Events.AddEventType<ItemImageSet>();
            options.Events.AddEventType<ItemImageRemoved>();
            options.Events.AddEventType<ItemArchived>();
            options.Events.AddEventType<ItemUnarchived>();
            options.Events.AddEventType<ItemCompositionChanged>();

            // Item commands query these write models (unique names and recipes, archived types, rarities and
            // components, the rarity order), and lists show a change right after it is saved.
            options.Projections.Add<ItemTypeProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<RarityProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<RarityOrderProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<ItemProjection>(ProjectionLifecycle.Inline);

            // Only a FetchForWriting concurrency lock: the snapshot can lag behind the events.
            options.Projections.Add<ItemCompositionProjection>(ProjectionLifecycle.Async);

            options.Schema.For<ItemTypeDocument>()
                .UniqueIndex(UniqueIndexType.Computed, type => type.NormalizedName);
            options.Schema.For<RarityDocument>()
                .UniqueIndex(UniqueIndexType.Computed, rarity => rarity.NormalizedName);
            // Two calls create two separate unique indexes; one call with both members would make one composite index.
            options.Schema.For<ItemDocument>()
                .UniqueIndex(UniqueIndexType.Computed, item => item.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, item => item.RecipeKey);

            options.Events.AddEventType<SubstanceTypeCreated>();
            options.Events.AddEventType<SubstanceTypeRenamed>();
            options.Events.AddEventType<SubstanceTypeArchived>();
            options.Events.AddEventType<SubstanceTypeUnarchived>();
            options.Events.AddEventType<SubstanceCreated>();
            options.Events.AddEventType<SubstanceDetailsChanged>();
            options.Events.AddEventType<SubstanceRecipeChanged>();
            options.Events.AddEventType<SubstanceImageSet>();
            options.Events.AddEventType<SubstanceImageRemoved>();
            options.Events.AddEventType<SubstanceArchived>();
            options.Events.AddEventType<SubstanceUnarchived>();

            // Substance commands query these write models (unique names and recipes, archived types and ingredients), and
            // lists show a change right after it is saved.
            options.Projections.Add<SubstanceTypeProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<SubstanceProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<SubstanceTypeDocument>()
                .UniqueIndex(UniqueIndexType.Computed, type => type.NormalizedName);
            options.Schema.For<SubstanceDocument>()
                .UniqueIndex(UniqueIndexType.Computed, substance => substance.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, substance => substance.RecipeKey);

            options.Events.AddEventType<DatapadCreated>();
            options.Events.AddEventType<DatapadDetailsChanged>();
            options.Events.AddEventType<DatapadArchived>();
            options.Events.AddEventType<DatapadUnarchived>();
            options.Events.AddEventType<DatapadFolderAdded>();
            options.Events.AddEventType<DatapadFolderEdited>();
            options.Events.AddEventType<DatapadFolderRemoved>();
            options.Events.AddEventType<DatapadFolderRestored>();
            options.Events.AddEventType<DatapadFileAdded>();
            options.Events.AddEventType<DatapadFileEdited>();
            options.Events.AddEventType<DatapadFileRemoved>();
            options.Events.AddEventType<DatapadFileRestored>();
            options.Events.AddEventType<DatapadItemEncrypted>();

            // Datapad commands query this write model (unique names and access codes, a repeated creation, media in
            // use), and lists show a change right after it is saved.
            options.Projections.Add<DatapadProjection>(ProjectionLifecycle.Inline);

            // Two calls create two separate unique indexes; one call with both members would make one composite index.
            options.Schema.For<DatapadDocument>()
                .UniqueIndex(UniqueIndexType.Computed, datapad => datapad.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, datapad => datapad.AccessCode);

            options.Events.AddEventType<DatapadOpened>();

            // A player reads the datapad right after opening it, and each of those requests loads its opening first.
            options.Projections.Add<DatapadOpeningProjection>(ProjectionLifecycle.Inline);

            // Each start and each win of a datapad challenge lists the openings of the session.
            options.Schema.For<DatapadOpeningDocument>().Index(opening => opening.CharacterSessionId);

            options.Events.AddEventType<DatapadItemHacked>();
            options.Events.AddEventType<HackedDatapadFileDecoded>();

            // The player reads what a success opened with the very next request.
            options.Projections.Add<DatapadAccessProjection>(ProjectionLifecycle.Inline);
        })
        .AddSubscriptionWithServices<MessageSentSubscription>(ServiceLifetime.Singleton)
        .AddSubscriptionWithServices<PlayerLiveSubscription>(ServiceLifetime.Singleton)
        .AddSubscriptionWithServices<WorkbenchProductSubscription>(ServiceLifetime.Singleton)
        .AddSubscriptionWithServices<HackingPlugSubscription>(ServiceLifetime.Singleton)
        .AddSubscriptionWithServices<HackingLogSubscription>(ServiceLifetime.Singleton)
        .AddAsyncDaemon(DaemonMode.Solo);

        services.AddSingleton<HackingSessionEndLog>();
        services.ConfigureMarten((provider, options) =>
            options.Listeners.Add(provider.GetRequiredService<HackingSessionEndLog>()));

        services.TryAddSingleton<IEventActorContext, BackgroundEventActorContext>();
        services.AddHealthChecks()
            .AddCheck<EventStoreReadinessHealthCheck>("event-store")
            .AddCheck<ProjectionFailuresHealthCheck>("projections")
            .AddCheck<PausedProjectionsHealthCheck>("paused-projections")
            .AddMartenParkedIdentitiesHealthCheck();

        return services;
    }

    /// <summary>Registers the template service of one card kind under the kind's <see cref="CardTemplateKeys"/> key.</summary>
    /// <param name="render">Picks the method that prints the kind's cards with a template source.</param>
    private static void AddCardTemplates<TDocument, TRenderer>(
        IServiceCollection services,
        CardTemplateKind kind,
        Func<TRenderer, Func<TDocument, byte[], CancellationToken, Task<byte[]>>> render)
        where TRenderer : notnull =>
        services.AddKeyedSingleton<ICardTemplateService<TDocument>>(kind.Name, (provider, _) =>
            new CardTemplateService<TDocument>(provider.GetRequiredService<CardTemplateStore>(), kind,
                render(provider.GetRequiredService<TRenderer>())));

    /// <summary>Registers the service of one section of the game settings.</summary>
    private static void AddGameSettings<TValues, TDocument>(
        IServiceCollection services,
        GameSettingsStream<TValues, TDocument> stream)
        where TValues : class
        where TDocument : class =>
        services.AddSingleton<IGameSettingsService<TValues>>(provider => new GameSettingsService<TValues, TDocument>(
            provider.GetRequiredService<AttributedSessionFactory>(), provider.GetRequiredService<TimeProvider>(), stream,
            provider.GetRequiredService<ILogger<GameSettingsService<TValues, TDocument>>>()));

    /// <summary>
    /// The folder of uploaded media: <c>Media:RootPath</c>, relative to the backend's own files unless absolute;
    /// <c>media</c> next to them by default.
    /// </summary>
    private static string MediaRootPath(IConfiguration configuration) =>
        Path.GetFullPath(configuration["Media:RootPath"] is { Length: > 0 } path ? path : "media", AppContext.BaseDirectory);
}
