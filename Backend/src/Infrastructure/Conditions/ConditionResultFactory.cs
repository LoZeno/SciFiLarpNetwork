using SciFiLarpNetwork.Backend.Application.Conditions;

namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions;

internal static class ConditionResultFactory
{
    extension<T>(ConditionResult<T>)
        where T : class
    {
        public static ConditionResult<T> Success(T value) => new(ConditionOutcome.Succeeded, value);

        public static ConditionResult<T> Failure(ConditionOutcome outcome) => new(outcome, null);

        /// <param name="holder">The name of the condition that has the code.</param>
        public static ConditionResult<T> SampleCodeAlreadyUsed(string holder) =>
            new(ConditionOutcome.SampleCodeAlreadyUsed, null, holder);
    }
}
