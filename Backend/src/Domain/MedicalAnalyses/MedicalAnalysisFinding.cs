namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>What a fictional medical analysis found.</summary>
public enum MedicalAnalysisFinding
{
    /// <summary>The conditions of the sample, or of the scanned character.</summary>
    Conditions,

    /// <summary>No condition has the sample code. This is a normal result, not an error.</summary>
    NotRecognized,

    /// <summary>The scanned character has no condition.</summary>
    Healthy,

    /// <summary>The scanned code is neither a character's current QR identifier nor a sample code. This is a normal result, not an error.</summary>
    NotBloodSample
}
