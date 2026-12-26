using System;
using System.Collections;
using System.Reflection;
using SovereignVector.Honors;
using SovereignVector.HonorsTests;
using UnityEngine;

namespace SovereignVector.ModuleStandalone
{
    public static class HonorsProgram
    {
        private static readonly string[] Tests =
        {
            "EligibleRescueAward",
            "AggressionDoesNotQualify",
            "RightsViolationAndUnresolvedAllegation",
            "IndependentCorroborationRequired",
            "SafeDecisionsAndTerminalState",
            "PosthumousAwardIsDelicateAndNeutral",
            "RepeatedAwardsCannotBeFarmed",
            "HighestAwardHasCampaignLimit",
            "EventKindsAndLunarAwardRules",
            "ConcreteResultAndFictionRequired",
            "DeterminismAndJsonRoundTrip",
            "AuthoredCampaignNominationsAreEligible"
        };

        public static int Main(string[] args)
        {
            if (args.Length != 1) return 2;
            StandaloneModuleResult result = new StandaloneModuleResult { Module = "Honors" };
            result.ContractProbe = StandaloneTestHarness.RunProbe(
                "JSON_STUB_PUBLIC_FIELDS_NESTED_LISTS_NULL_UNICODE_ROUND_TRIP", ProbeJsonRoundTrip);
            StandaloneTestHarness.RunVoidRunAll(delegate { HonorsSelfTests.RunAll(); }, result);
            if (result.RunAllCompleted)
            {
                result.RunAllTotal = Tests.Length;
                result.RunAllPassed = Tests.Length;
                result.RunAllFailed = 0;
            }
            StandaloneTestHarness.RunDeclaredStaticTests(typeof(HonorsSelfTests), Tests, true, result);
            result.Write(args[0]);
            StandaloneTestHarness.PrintSummary(result);
            Console.WriteLine("Honors JSON contract probe: " + (result.ContractProbe.Passed ? "PASS" : "FAIL"));
            return StandaloneTestHarness.ExitCode(result);
        }

        private static void ProbeJsonRoundTrip()
        {
            HonorsEngine engine = new HonorsEngine();
            engine.StartNew("RUS", 4);
            HeroicActNomination nomination = HeroicActContent.ForStorm("RUS", 4);
            string caseId;
            string reason;
            Assert(engine.SubmitNomination(nomination, out caseId, out reason), "Submit failed: " + reason);
            HonorsDecisionRecord record;
            Assert(engine.Decide(caseId, HonorsDecisions.Defer, string.Empty, "Проверка Unicode", out record, out reason),
                "Decide failed: " + reason);
            engine.State.Cases[0].Nomination.Title = null;
            engine.State.NextCaseSequence = 7;

            string json = JsonUtility.ToJson(engine.State, true);
            Assert(json == JsonUtility.ToJson(engine.State, true), "Serialization is not deterministic.");
            HonorsState copy = JsonUtility.FromJson<HonorsState>(json);
            Assert(copy != null, "Deserializer returned null.");
            AssertPublicFieldsEqual(engine.State, copy, "HonorsState");
            Assert(json == JsonUtility.ToJson(copy, true), "Exact JSON round-trip failed.");
            Assert(copy.Cases[0].Nomination.Evidence.Count == 3, "Nested evidence list was not preserved.");
            Assert(copy.Cases[0].Nomination.Summary.Contains("Спасатель"), "Unicode text was not preserved.");
        }

        private static void AssertPublicFieldsEqual(object expected, object actual, string path)
        {
            if (expected == null || actual == null)
            {
                Assert(expected == null && actual == null, path + ": null mismatch.");
                return;
            }
            Type type = expected.GetType();
            Assert(type == actual.GetType(), path + ": type mismatch.");
            if (type == typeof(string) || type.IsPrimitive || type.IsEnum || type.IsValueType)
            {
                Assert(object.Equals(expected, actual), path + ": value mismatch.");
                return;
            }
            IEnumerable expectedItems = expected as IEnumerable;
            if (expectedItems != null)
            {
                IEnumerator left = expectedItems.GetEnumerator();
                IEnumerator right = ((IEnumerable)actual).GetEnumerator();
                int index = 0;
                while (true)
                {
                    bool hasLeft = left.MoveNext();
                    bool hasRight = right.MoveNext();
                    Assert(hasLeft == hasRight, path + ": list length mismatch.");
                    if (!hasLeft) break;
                    AssertPublicFieldsEqual(left.Current, right.Current, path + "[" + index + "]");
                    index++;
                }
                return;
            }
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            Assert(fields.Length > 0, path + ": no public fields to verify.");
            for (int i = 0; i < fields.Length; i++)
                AssertPublicFieldsEqual(fields[i].GetValue(expected), fields[i].GetValue(actual), path + "." + fields[i].Name);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
