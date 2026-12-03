using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal static class DatapadResultFactory
{
    extension<T>(DatapadResult<T>)
        where T : class
    {
        public static DatapadResult<T> Success(T value) => new(DatapadOutcome.Succeeded, value, []);

        public static DatapadResult<T> Failure(DatapadOutcome outcome) => new(outcome, null, []);

        public static DatapadResult<T> Unknown(DatapadOutcome outcome, IReadOnlyList<Guid> unknownIds) =>
            new(outcome, null, unknownIds);
    }
}
