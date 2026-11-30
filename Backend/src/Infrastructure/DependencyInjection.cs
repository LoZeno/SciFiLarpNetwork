using JasperFx.Events;
using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Schema;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.EventSourcing;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.AdministratorEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CardFlagEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CardTemplateEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterStatEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ItemCopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ItemEvents;
using SciFiLarpNetwork.Backend.Domain.Events.ItemTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.LarpEventEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NetworkEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.PlayerEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RarityEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RunningNumberEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SkillEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.TalentEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.News;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using Weasel.Core;

namespace SciFiLarpNetwork.Backend.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEventStore(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("EventStore");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.TryAddSingleton(TimeProvider.System);
        // The message subscription logs failed live updates; AddLogging only adds what the host has not registered.
        services.AddLogging();
        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddSingleton<AttributedSessionFactory>();
        services.AddSingleton<IAdministratorProvisioningService, AdministratorProvisioningService>();
        services.AddSingleton<IAdministratorSessionService, AdministratorSessionService>();
        services.AddSingleton<IAdministratorAccountService, AdministratorAccountService>();
        services.AddSingleton<ITalentService, TalentService>();
        services.AddSingleton<ISkillService, SkillService>();
        services.AddSingleton<ICardFlagService, CardFlagService>();
        services.AddSingleton<INetworkService, NetworkService>();
        services.AddSingleton<INetworkBackgroundImageService, NetworkBackgroundImageService>();
        services.AddSingleton<IPlayerService, PlayerService>();
        services.AddSingleton<ICharacterService, CharacterService>();
        services.AddSingleton<ICharacterStatService, CharacterStatService>();
        services.AddSingleton<ICharacterSkillService, CharacterSkillService>();
        services.AddSingleton<ICharacterCardService, CharacterCardService>();
        services.AddSingleton<CardTemplateStore>();
        services.AddSingleton<ICharacterCardTemplateService, CharacterCardTemplateService>();
        services.AddSingleton<IItemCardTemplateService, ItemCardTemplateService>();
        services.AddSingleton<ILarpEventService, LarpEventService>();
        services.AddSingleton<ILarpEventDayService, LarpEventDayService>();
        services.AddSingleton<ILarpEventParticipantService, LarpEventParticipantService>();
        services.AddSingleton<ILarpEventCardService, LarpEventCardService>();
        services.AddSingleton<IMessageService, MessageService>();
        services.TryAddSingleton<IMessageNotifications, NoMessageNotifications>();
        services.AddSingleton(new MediaFileStore(MediaRootPath(configuration)));
        services.AddSingleton<INewsStoryService, NewsStoryService>();
        services.AddSingleton<INewsMediaService, NewsMediaService>();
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
        services.AddHostedService<EventStoreSchemaInitializer>();
        services.AddMarten(options =>
        {
            options.Connection(connectionString);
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

            options.Events.AddEventType<NetworkCreated>();
            options.Events.AddEventType<NetworkDetailsChanged>();
            options.Events.AddEventType<NetworkBackgroundImageSet>();
            options.Events.AddEventType<NetworkBackgroundImageRemoved>();
            options.Events.AddEventType<NetworkEnabled>();
            options.Events.AddEventType<NetworkDisabled>();
            options.Events.AddEventType<NetworkMadeDefault>();
            options.Events.AddEventType<NetworkDefaultCleared>();
            options.Events.AddEventType<DefaultNetworkChosen>();

            // Network commands query this write model (unique names and codes, the current default).
            options.Projections.Add<NetworkProjection>(ProjectionLifecycle.Inline);

            // Only a FetchForWriting concurrency lock: the snapshot can lag behind the events.
            options.Projections.Add<NetworkDefaultProjection>(ProjectionLifecycle.Async);

            // Two calls create two separate unique indexes; one call with both members would make one composite index.
            options.Schema.For<NetworkDocument>()
                .UniqueIndex(UniqueIndexType.Computed, network => network.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, network => network.Code);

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
            options.Events.AddEventType<CharacterExperienceChanged>();
            options.Events.AddEventType<CharacterNetworkChanged>();
            options.Events.AddEventType<CharacterStatusChanged>();
            options.Events.AddEventType<CharacterStatValuesChanged>();
            options.Events.AddEventType<CharacterSkillsChanged>();
            options.Events.AddEventType<CharacterQrIdentifierRegenerated>();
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

            options.Events.AddEventType<NewsStoryCreated>();
            options.Events.AddEventType<NewsStoryEdited>();
            options.Events.AddEventType<NewsMediaUploaded>();
            options.Events.AddEventType<NewsMediaReferenced>();
            options.Events.AddEventType<NewsMediaRemoved>();

            // Saving reads these write models (a repeated submission, media in use), and the list and details show a
            // story or media item right after it is saved.
            options.Projections.Add<NewsStoryProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<NewsMediaProjection>(ProjectionLifecycle.Inline);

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
            options.Events.AddEventType<ItemPrintCreated>();
            options.Events.AddEventType<ItemCopyPrinted>();
            options.Events.AddEventType<ItemCopyDeactivated>();
            options.Events.AddEventType<ItemCopyReactivated>();

            // Item commands query these write models (unique names and recipes, archived types, rarities and
            // components, the rarity order, a repeated print), and lists show a change right after it is saved.
            options.Projections.Add<ItemTypeProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<RarityProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<RarityOrderProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<ItemProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<ItemCopyProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<ItemPrintProjection>(ProjectionLifecycle.Inline);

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
            options.Events.AddEventType<SubstancePrintCreated>();
            options.Events.AddEventType<SubstanceCopyPrinted>();
            options.Events.AddEventType<SubstanceCopyDeactivated>();
            options.Events.AddEventType<SubstanceCopyReactivated>();

            // Substance commands query these write models (unique names and recipes, archived types and ingredients, a
            // repeated print), and lists show a change right after it is saved.
            options.Projections.Add<SubstanceTypeProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<SubstanceProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<SubstanceCopyProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<SubstancePrintProjection>(ProjectionLifecycle.Inline);

            options.Schema.For<SubstanceTypeDocument>()
                .UniqueIndex(UniqueIndexType.Computed, type => type.NormalizedName);
            options.Schema.For<SubstanceDocument>()
                .UniqueIndex(UniqueIndexType.Computed, substance => substance.NormalizedName)
                .UniqueIndex(UniqueIndexType.Computed, substance => substance.RecipeKey);
        })
        .AddSubscriptionWithServices<MessageSentSubscription>(ServiceLifetime.Singleton)
        .AddAsyncDaemon(DaemonMode.Solo);

        services.TryAddSingleton<IEventActorContext, BackgroundEventActorContext>();
        services.AddHealthChecks()
            .AddCheck<EventStoreReadinessHealthCheck>("event-store", tags: ["ready"]);

        return services;
    }

    /// <summary>
    /// The folder of uploaded media: <c>Media:RootPath</c>, relative to the backend's own files unless absolute;
    /// <c>media</c> next to them by default.
    /// </summary>
    private static string MediaRootPath(IConfiguration configuration) =>
        Path.GetFullPath(configuration["Media:RootPath"] is { Length: > 0 } path ? path : "media", AppContext.BaseDirectory);
}
