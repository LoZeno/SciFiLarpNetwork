namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>What a fictional medical analysis found.</summary>
public enum MedicalAnalysisFinding
{
    /// <summary>The conditions of the sample.</summary>
    Conditions,

    /// <summary>No condition has the sample code. This is a normal result, not an error.</summary>
    NotRecognized
}
