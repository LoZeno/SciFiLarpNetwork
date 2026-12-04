namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>An item, substance or datapad that can be put on the print list.</summary>
/// <param name="Kind">The API's subject kind, for example <c>item</c>.</param>
/// <param name="DisplayName">The name and its type, or a datapad's access code.</param>
public sealed record EventPrintSubjectChoice(string Kind, Guid SubjectId, string Name, string DisplayName)
{
    public override string ToString() => DisplayName;
}
