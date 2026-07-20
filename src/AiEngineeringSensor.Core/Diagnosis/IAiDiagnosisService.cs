using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Diagnosis;

/// <summary>
/// Turns an Observation (PR + build/test signal) into a short human-readable
/// diagnosis. Implemented by AiEngineeringSensor.Ai using Claude, but Core
/// never references that project - only this abstraction.
/// </summary>
public interface IAiDiagnosisService
{
    /// <summary>
    /// Returns null if a diagnosis could not be produced (no API key
    /// configured, the API call failed, etc). Callers should treat that as
    /// "no diagnosis available yet", not as an error to propagate.
    /// </summary>
    Task<string?> DiagnoseAsync(Observation observation, CancellationToken cancellationToken = default);
}
