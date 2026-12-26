using System;
using SovereignVector.DifficultyTests;

namespace SovereignVector.ModuleStandalone
{
    public static class DifficultyProgram
    {
        private static readonly string[] Tests =
        {
            "CatalogContainsThreeImmutableDefinitions",
            "NormalMatchesBaseline",
            "CountryStartingProfilesKeepTheirDistances",
            "TwentyFourMonthEconomyIsOrdered",
            "EasyDoesNotGuaranteeLunarSuccess",
            "HardRetainsFeasibleLunarAccess",
            "AiPaceAndQualityAreOrdered",
            "CrisisScalingIsOrderedAndBounded",
            "HintsRemainSupplemental",
            "InvalidArgumentsAreRejected"
        };

        public static int Main(string[] args)
        {
            if (args.Length != 1) return 2;
            StandaloneModuleResult result = new StandaloneModuleResult { Module = "Difficulty" };
            StandaloneTestHarness.RunVoidRunAll(delegate { DifficultySelfTests.RunAll(); }, result);
            if (result.RunAllCompleted)
            {
                result.RunAllTotal = Tests.Length;
                result.RunAllPassed = Tests.Length;
                result.RunAllFailed = 0;
            }
            StandaloneTestHarness.RunDeclaredStaticTests(typeof(DifficultySelfTests), Tests, true, result);
            result.Write(args[0]);
            StandaloneTestHarness.PrintSummary(result);
            return StandaloneTestHarness.ExitCode(result);
        }
    }
}
