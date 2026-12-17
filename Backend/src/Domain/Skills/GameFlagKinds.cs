namespace SciFiLarpNetwork.Backend.Domain.Skills;

public static class GameFlagKinds
{
    extension(GameFlag flag)
    {
        /// <summary>
        /// Whether the flag raises a level instead of opening a feature. It counts only with its access flag, so a
        /// feature is never opened by it.
        /// </summary>
        public bool IsImprovement => flag is GameFlag.ImprovesHacking
            or GameFlag.ImprovesCybersecurity
            or GameFlag.ImprovesMedicalChemistry
            or GameFlag.ImprovesBiochemistry
            or GameFlag.ImprovesItemCreation;
    }
}
