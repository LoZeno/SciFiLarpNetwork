using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration;

// Each collection has its own test host and database, so collections run side by side while the tests inside one
// collection run one at a time. There is one collection per feature folder, except CardTemplates: its API tests render
// with Typst and have their own collection, so the folder does not finish the run last. Encryption and Datapads are split in
// two for the same reason. The class names follow xUnit's convention for collection definitions.
#pragma warning disable CA1711

[CollectionDefinition("AccessCards database")]
public sealed class AccessCardsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Api database")]
public sealed class ApiDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachAlerts database")]
public sealed class BreachAlertsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachMessages database")]
public sealed class BreachMessagesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachNews database")]
public sealed class BreachNewsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Breaches database")]
public sealed class BreachesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CardTemplates database")]
public sealed class CardTemplatesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CardTemplatesApi database")]
public sealed class CardTemplatesApiDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CharacterCards database")]
public sealed class CharacterCardsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CharacterCategories database")]
public sealed class CharacterCategoriesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Conditions database")]
public sealed class ConditionsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Contacts database")]
public sealed class ContactsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Copies database")]
public sealed class CopiesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Datapads database")]
public sealed class DatapadsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("DatapadHacking database")]
public sealed class DatapadHackingDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Devices database")]
public sealed class DevicesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("EventPrints database")]
public sealed class EventPrintsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("GameSettings database")]
public sealed class GameSettingsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingLog database")]
public sealed class HackingLogDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingPlugs database")]
public sealed class HackingPlugsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Items database")]
public sealed class ItemsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("LarpEvents database")]
public sealed class LarpEventsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Media database")]
public sealed class MediaDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Mailbox database")]
public sealed class MailboxDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("ProtectionLevels database")]
public sealed class ProtectionLevelsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("EncryptedItems database")]
public sealed class EncryptedItemsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Encryption database")]
public sealed class EncryptionDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingChallenges database")]
public sealed class HackingChallengesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("MedicalAnalyses database")]
public sealed class MedicalAnalysesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Messages database")]
public sealed class MessagesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("NetworkSignIn database")]
public sealed class NetworkSignInDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Networks database")]
public sealed class NetworksDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("News database")]
public sealed class NewsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Players database")]
public sealed class PlayersDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Skills database")]
public sealed class SkillsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Storages database")]
public sealed class StoragesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Substances database")]
public sealed class SubstancesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Workbenches database")]
public sealed class WorkbenchesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;
#pragma warning restore CA1711
