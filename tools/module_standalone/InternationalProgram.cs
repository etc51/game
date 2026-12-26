using System;
using System.Collections.Generic;
using SovereignVector.International.Tests;

namespace SovereignVector.ModuleStandalone
{
    public static class InternationalProgram
    {
        private static readonly string[] TestIds =
        {
            "T01_ICC_NO_LINK_NON_PARTY",
            "T02_ICC_TERRITORIAL_LINK_NON_PARTY_NATIONAL",
            "T03_ICC_AD_HOC_SCOPE",
            "T04_UNSC_REFERRAL_ADOPTED_AND_VETOED",
            "T05_UNGA_NOT_UNSC_OR_COURT",
            "T06_ICC_ICJ_SEPARATION",
            "T07_ICJ_NO_CONSENT",
            "T08_DETERMINISTIC_SURRENDER_AFTER_LOAD",
            "T09_EMPTY_ORGAN_NO_QUORUM",
            "T10_EMPTY_COALITION_SANCTIONS",
            "T11_SAVE_ROUND_TRIP_ALL_PHASES",
            "T12_NO_SOFT_LOCK_24_MONTHS",
            "T13_ZERO_AP_MANDATORY_RESPONSE",
            "T14_ROUTE_REQUESTED_STATE_ONLY",
            "T15_POSTPONEMENT_NEITHER_SURRENDER_NOR_FINAL_REFUSAL",
            "A01_IDEMPOTENCY_AND_REVISION",
            "A02_NULL_SAFE_LOAD_AND_CATALOG"
        };

        private static readonly string[] MethodNames =
        {
            "T01", "T02", "T03", "T04", "T05", "T06", "T07", "T08", "T09", "T10",
            "T11", "T12", "T13", "T14", "T15", "A01", "A02"
        };

        public static int Main(string[] args)
        {
            if (args.Length != 1) return 2;
            StandaloneModuleResult result = new StandaloneModuleResult { Module = "International" };
            result.RunAllInvoked = true;
            try
            {
                List<InternationalSelfTestResult> tests = InternationalSelfTests.RunAll();
                result.RunAllCompleted = true;
                result.RunAllTotal = tests.Count;
                result.RunAllPassed = 0;
                result.RunAllFailed = 0;
                for (int i = 0; i < tests.Count; i++)
                {
                    StandaloneTestCase test = new StandaloneTestCase
                    {
                        Id = tests[i].id,
                        Passed = tests[i].passed,
                        Message = tests[i].message
                    };
                    result.RunAllTests.Add(test);
                    if (test.Passed) result.RunAllPassed++;
                    else result.RunAllFailed++;
                }
            }
            catch (Exception exception)
            {
                StandaloneTestHarness.CaptureException(exception,
                    out result.RunAllExceptionType, out result.RunAllMessage, out result.RunAllStackTrace);
            }

            StandaloneTestHarness.RunDeclaredStaticTests(typeof(InternationalSelfTests), MethodNames, false, result);
            for (int i = 0; i < result.DiagnosticTests.Count && i < TestIds.Length; i++)
                result.DiagnosticTests[i].Id = TestIds[i] + " / " + MethodNames[i];

            result.Write(args[0]);
            StandaloneTestHarness.PrintSummary(result);
            return StandaloneTestHarness.ExitCode(result);
        }
    }
}
