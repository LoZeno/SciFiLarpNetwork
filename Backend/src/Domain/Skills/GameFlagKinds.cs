namespace SciFiLarpNetwork.Backend.Domain.Skills;

public static class GameFlagKinds
{
    extension(GameFlag flag)
    {
        /// <summary>
        /// Whether the flag raises a level instead of opening a feature. It counts only with its access flag, so a
        /// feature is never opened by it.
        /// </summary>
        public bool IsImprovement => flag.AccessFlag is not null;

        /// <summary>The access flag an improvement flag counts with; <see langword="null"/> for every other flag.</summary>
        public GameFlag? AccessFlag => flag switch
        {
            GameFlag.ImprovesHacking => GameFlag.AccessHacking,
            GameFlag.ImprovesCybersecurity => GameFlag.AccessCybersecurity,
            GameFlag.ImprovesMedicalChemistry => GameFlag.AccessMedicalChemistryLab,
            GameFlag.ImprovesBiochemistry => GameFlag.AccessBiochemistryLab,
            GameFlag.ImprovesItemCreation => GameFlag.AccessTechnicalWorkbench,
            _ => null
        };
    }
}
