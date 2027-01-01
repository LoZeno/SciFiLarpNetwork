using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration;

// Each collection has its own test host and database, so collections run side by side while the tests inside one
// collection run one at a time. There is one collection per feature folder, except CardTemplates: its API tests render
// with Typst and have their own collection, so the folder does not finish the run last. Encryption and Datapads are split in
// two for the same reason. The class names follow xUnit's convention for collection definitions.
//
// CI runs the collections in three parts, each on a machine of its own: those with Part 1, those with Part 2, and every
// other one, so a new collection is never left out (see the testing strategy). Keep the parts about equally long.
#pragma warning disable CA1711

[CollectionDefinition("AccessCards database")]
[Trait("Part", "2")]
public sealed class AccessCardsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Api database")]
public sealed class ApiDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachAlerts database")]
[Trait("Part", "1")]
public sealed class BreachAlertsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachMessages database")]
[Trait("Part", "1")]
public sealed class BreachMessagesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("BreachNews database")]
[Trait("Part", "2")]
public sealed class BreachNewsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Breaches database")]
[Trait("Part", "1")]
public sealed class BreachesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CardTemplates database")]
[Trait("Part", "1")]
public sealed class CardTemplatesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CardTemplatesApi database")]
[Trait("Part", "1")]
public sealed class CardTemplatesApiDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CharacterCards database")]
[Trait("Part", "1")]
public sealed class CharacterCardsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("CharacterCategories database")]
[Trait("Part", "1")]
public sealed class CharacterCategoriesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Conditions database")]
[Trait("Part", "2")]
public sealed class ConditionsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Contacts database")]
public sealed class ContactsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Copies database")]
[Trait("Part", "2")]
public sealed class CopiesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Datapads database")]
[Trait("Part", "1")]
public sealed class DatapadsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("DatapadHacking database")]
public sealed class DatapadHackingDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Devices database")]
[Trait("Part", "2")]
public sealed class DevicesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("EventPrints database")]
[Trait("Part", "1")]
public sealed class EventPrintsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("GameSettings database")]
public sealed class GameSettingsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingLog database")]
[Trait("Part", "1")]
public sealed class HackingLogDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingPlugs database")]
public sealed class HackingPlugsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Items database")]
[Trait("Part", "2")]
public sealed class ItemsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("LarpEvents database")]
public sealed class LarpEventsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Media database")]
[Trait("Part", "2")]
public sealed class MediaDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Mailbox database")]
[Trait("Part", "2")]
public sealed class MailboxDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("ProtectionLevels database")]
[Trait("Part", "2")]
public sealed class ProtectionLevelsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("EncryptedItems database")]
[Trait("Part", "2")]
public sealed class EncryptedItemsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Encryption database")]
[Trait("Part", "1")]
public sealed class EncryptionDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("HackingChallenges database")]
public sealed class HackingChallengesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("MedicalAnalyses database")]
[Trait("Part", "2")]
public sealed class MedicalAnalysesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Messages database")]
[Trait("Part", "2")]
public sealed class MessagesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("NetworkSignIn database")]
public sealed class NetworkSignInDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Networks database")]
public sealed class NetworksDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("News database")]
[Trait("Part", "1")]
public sealed class NewsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Players database")]
[Trait("Part", "1")]
public sealed class PlayersDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Skills database")]
public sealed class SkillsDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Storages database")]
public sealed class StoragesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Substances database")]
[Trait("Part", "2")]
public sealed class SubstancesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;

[CollectionDefinition("Workbenches database")]
public sealed class WorkbenchesDatabaseCollection : ICollectionFixture<AdministratorAuthenticationFactory>;
#pragma warning restore CA1711
