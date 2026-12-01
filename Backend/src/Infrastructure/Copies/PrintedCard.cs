namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>One card to print: the subject's current details and the QR code printed on it.</summary>
internal sealed record PrintedCard<TSubject>(TSubject Subject, string QrCode)
    where TSubject : class;
