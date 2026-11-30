using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

internal static class SubstanceResultFactory
{
    extension<T>(SubstanceResult<T>)
        where T : class
    {
        public static SubstanceResult<T> Success(T value) => new(SubstanceOutcome.Succeeded, value, []);

        public static SubstanceResult<T> Failure(SubstanceOutcome outcome) => new(outcome, null, []);

        public static SubstanceResult<T> Unknown(SubstanceOutcome outcome, IReadOnlyList<Guid> unknownIds) =>
            new(outcome, null, unknownIds);
    }
}
