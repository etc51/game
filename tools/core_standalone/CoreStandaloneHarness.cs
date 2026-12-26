using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SovereignVector.Core;
using SovereignVector.Difficulty;
using UnityEngine;

namespace SovereignVector.CoreStandalone
{
    [Serializable]
    public sealed class TestResult
    {
        public string name = string.Empty;
        public bool passed;
        public long duration_ms;
        public string exception_type = string.Empty;
        public string message = string.Empty;
        public string stack_trace = string.Empty;
    }

    [Serializable]
    public sealed class CampaignResult
    {
        public string status = "not_run";
        public bool passed;
        public string failure_reason = string.Empty;
        public int commands;
        public int month;
        public int act;
        public bool is_finished;
        public bool is_victory;
        public string ending_id = string.Empty;
        public string ending_reason = string.Empty;
        public int decision_count;
        public int economic_action_count;
        public bool mission_attempted;
        public bool all_choices_blocked;
        public string blocked_event_id = string.Empty;
        public List<string> blocked_reasons = new List<string>();
        public bool unknown_pending_event;
        public bool no_progress;
        public string exception_type = string.Empty;
        public string exception = string.Empty;
        public string stack_trace = string.Empty;
        public string full_state_sha256 = string.Empty;
        public string canonical_state_sha256 = string.Empty;
        public string trace_sha256 = string.Empty;
        public string trace_on_failure = string.Empty;
        public bool save_load_performed;
        public bool save_load_canonical_match;
        public string save_load_slot = string.Empty;
        [NonSerialized]
        public string trace_text = string.Empty;
    }

    [Serializable]
    public sealed class CampaignPairResult
    {
        public string iso3 = string.Empty;
        public string difficulty = string.Empty;
        public string strategy = string.Empty;
        public int seed;
        public bool passed;
        public string comparison_error = string.Empty;
        public CampaignResult baseline = new CampaignResult();
        public CampaignResult replay = new CampaignResult();
        public CampaignResult save_load_replay = new CampaignResult();
    }

    [Serializable]
    public sealed class EndingCount
    {
        public string ending_id = string.Empty;
        public int count;
        public int victories;
    }

    [Serializable]
    public sealed class MatrixSummary
    {
        public int campaigns_total;
        public int campaigns_passed;
        public int campaigns_failed;
        public int replays_total;
        public int replays_passed;
        public int replays_failed;
        public int save_load_total;
        public int save_load_passed;
        public int save_load_failed;
        public int pairs_total;
        public int pairs_passed;
        public int pairs_failed;
        public int all_choices_blocked_count;
        public int unknown_pending_event_count;
        public int no_progress_count;
        public int exception_count;
        public int victory_count;
        public bool passed;
        public List<EndingCount> endings = new List<EndingCount>();
        public List<CampaignPairResult> cases = new List<CampaignPairResult>();
    }

    [Serializable]
    public sealed class HarnessReport
    {
        public string schema_version = "core-standalone-harness-v1";
        public string started_utc = string.Empty;
        public string finished_utc = string.Empty;
        public string runtime_version = string.Empty;
        public string os_version = string.Empty;
        public bool is_64_bit_process;
        public bool python_reference_used;
        public bool self_tests_available;
        public string self_tests_unavailable_reason = string.Empty;
        public TestResult run_all = new TestResult();
        public int self_tests_total;
        public int self_tests_passed;
        public int self_tests_failed;
        public List<TestResult> self_tests = new List<TestResult>();
        public int regression_total;
        public int regression_passed;
        public int regression_failed;
        public List<TestResult> regression_tests = new List<TestResult>();
        public MatrixSummary matrix = new MatrixSummary();
        public bool core_execution_passed;
        public string fatal_error = string.Empty;
        public string fatal_stack_trace = string.Empty;
        public List<string> limitations = new List<string>();
    }

    public static class CoreStandaloneHarness
    {
        private static readonly string[] Countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
        private static readonly DifficultyId[] Difficulties = { DifficultyId.Easy, DifficultyId.Normal, DifficultyId.Hard };
        private static readonly string[] Strategies = { "balanced", "industry_economy", "research_space" };
        private const int CommandLimit = 256;

        public static int Main(string[] args)
        {
            if (args == null || args.Length < 2)
            {
                Console.Error.WriteLine("Usage: CoreStandaloneHarness.exe <report-json-path> <save-sandbox-directory>");
                return 64;
            }

            string reportPath = Path.GetFullPath(args[0]);
            string saveRoot = Path.GetFullPath(args[1]);
            HarnessReport report = new HarnessReport();
            report.started_utc = DateTime.UtcNow.ToString("o");
            report.runtime_version = Environment.Version.ToString();
            report.os_version = Environment.OSVersion.ToString();
            report.is_64_bit_process = Environment.Is64BitProcess;
            report.python_reference_used = false;
            report.limitations.Add("UnityEngine.JsonUtility заменён standalone-адаптером DataContractJsonSerializer; parity с Unity JSON не проверялась.");
            report.limitations.Add("Unity Editor, Unity player, render и player-сборки не запускались.");
            report.limitations.Add("Матрица проверяет исполнение C# Core, завершение и воспроизводимость; законные поражения не считаются дефектом.");
            report.limitations.Add("Стратегии являются детерминированными тестовыми драйверами, а не доказательством игрового баланса.");
            report.limitations.Add("Полный state hash включает журнал; canonical hash исключает только Log для сравнения продолжения после Load, который добавляет запись журнала.");

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                Directory.CreateDirectory(saveRoot);
                RunSelfTests(report);
                RunRegressionTests(report);
                RunMatrix(report, saveRoot);
                bool runAllPassed = report.self_tests_available && report.run_all.passed;
                bool selfTestsPassed = report.self_tests_available && report.self_tests_total > 0 &&
                    report.self_tests_failed == 0 && report.self_tests_passed == report.self_tests_total;
                report.core_execution_passed = runAllPassed && selfTestsPassed &&
                    report.regression_failed == 0 && report.regression_total > 0 && report.matrix.passed;
            }
            catch (Exception exception)
            {
                report.fatal_error = exception.ToString();
                report.fatal_stack_trace = exception.StackTrace ?? string.Empty;
                report.core_execution_passed = false;
            }
            finally
            {
                report.finished_utc = DateTime.UtcNow.ToString("o");
            }

            try
            {
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Не удалось записать harness report: " + exception);
                return 3;
            }

            Console.WriteLine("SELF_TESTS=" + report.self_tests_passed + "/" + report.self_tests_total +
                "; RUN_ALL=" + report.run_all.passed +
                "; REGRESSION=" + report.regression_passed + "/" + report.regression_total +
                "; MATRIX_PAIRS=" + report.matrix.pairs_passed + "/" + report.matrix.pairs_total +
                "; CORE_EXECUTION_PASSED=" + report.core_execution_passed);
            return report.core_execution_passed ? 0 : 2;
        }

        private static void RunSelfTests(HarnessReport report)
        {
            Type testsType = Assembly.GetExecutingAssembly().GetType("SovereignVector.CoreTests.CoreSelfTests", false);
            if (testsType == null)
            {
                report.self_tests_available = false;
                report.self_tests_unavailable_reason = "CoreSelfTests.cs не входит в эту matrix-only компиляцию; см. ошибки primary compile в итоговом отчёте.";
                report.run_all.name = "CoreSelfTests.RunAll";
                report.run_all.passed = false;
                report.run_all.message = report.self_tests_unavailable_reason;
                return;
            }

            report.self_tests_available = true;
            MethodInfo runAll = testsType.GetMethod("RunAll", BindingFlags.Public | BindingFlags.Static);
            if (runAll == null)
            {
                report.run_all.name = "CoreSelfTests.RunAll";
                report.run_all.passed = false;
                report.run_all.message = "Публичный статический RunAll() не найден.";
            }
            else
            {
                report.run_all = InvokeTest(testsType, runAll, "CoreSelfTests.RunAll");
            }

            MethodInfo[] methods = testsType.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            Array.Sort(methods, delegate(MethodInfo left, MethodInfo right) { return left.MetadataToken.CompareTo(right.MetadataToken); });
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method.Name == "RunAll" || method.ReturnType != typeof(void) || method.GetParameters().Length != 0)
                    continue;
                TestResult result = InvokeTest(testsType, method, "CoreSelfTests." + method.Name);
                report.self_tests.Add(result);
            }
            report.self_tests_total = report.self_tests.Count;
            for (int i = 0; i < report.self_tests.Count; i++)
            {
                if (report.self_tests[i].passed)
                    report.self_tests_passed++;
                else
                    report.self_tests_failed++;
            }
        }

        private static TestResult InvokeTest(Type type, MethodInfo method, string displayName)
        {
            TestResult result = new TestResult();
            result.name = displayName;
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                method.Invoke(null, null);
                result.passed = true;
            }
            catch (Exception exception)
            {
                Exception actual = Unwrap(exception);
                result.passed = false;
                result.exception_type = actual.GetType().FullName;
                result.message = actual.Message;
                result.stack_trace = actual.ToString();
            }
            finally
            {
                stopwatch.Stop();
                result.duration_ms = stopwatch.ElapsedMilliseconds;
            }
            return result;
        }

        private static void RunRegressionTests(HarnessReport report)
        {
            report.regression_tests.Add(RunRegression("GetChoicePreview.NullBeforeStart", delegate
            {
                CampaignEngine engine = new CampaignEngine();
                AssertEqual(string.Empty, engine.GetChoicePreview(null), "null preview до старта должен возвращать пустую строку");
            }));
            report.regression_tests.Add(RunRegression("GetChoicePreview.NullAfterStartAndCanAffordNull", delegate
            {
                CampaignEngine engine = new CampaignEngine();
                engine.StartNew("RUS", 12001, DifficultyId.Hard);
                string before = JsonUtility.ToJson(engine.State, false);
                AssertEqual(string.Empty, engine.GetChoicePreview(null), "null preview после старта должен возвращать пустую строку");
                string reason;
                AssertTrue(!engine.CanAfford((ChoiceDefinition)null, out reason) && !string.IsNullOrEmpty(reason),
                    "CanAfford(null) должен безопасно отклонять вариант с причиной");
                AssertEqual(before, JsonUtility.ToJson(engine.State, false), "null-проверки не должны менять состояние");
            }));
            report.regression_tests.Add(RunRegression("GetChoicePreview.ScaledRangeAndStatePurity", delegate
            {
                for (int i = 0; i < Difficulties.Length; i++)
                {
                    CampaignEngine engine = new CampaignEngine();
                    engine.StartNew("RUS", 12100 + i, Difficulties[i]);
                    engine.State.PendingEventIds.Clear();
                    engine.State.PendingEventIds.Add("evt_act03_budget");
                    EventDefinition current = engine.TryGetCurrentEvent();
                    ChoiceDefinition choice = FindChoice(current, "budget_external");
                    AssertTrue(choice != null, "Не найден budget_external");
                    string before = JsonUtility.ToJson(engine.State, false);
                    int rngState = engine.State.RngState;
                    string preview = engine.GetChoicePreview(choice);
                    Effect original = choice.Effects[2];
                    DifficultyModifiers modifiers = DifficultyCatalog.Get(Difficulties[i]).Modifiers;
                    int scaledMinimum = original.Min < 0 ? modifiers.ScaleCrisisStatPenalty(original.Min) : original.Min;
                    int scaledMaximum = original.Max < 0 ? modifiers.ScaleCrisisStatPenalty(original.Max) : original.Max;
                    string expectedRange = scaledMinimum == scaledMaximum
                        ? scaledMinimum.ToString()
                        : scaledMinimum + "…" + (scaledMaximum > 0 ? "+" + scaledMaximum : scaledMaximum.ToString());
                    AssertTrue(preview.Contains(choice.Preview ?? string.Empty), "Preview потерял исходный текст");
                    bool changed = scaledMinimum != original.Min || scaledMaximum != original.Max;
                    if (changed)
                    {
                        AssertTrue(preview.Contains("С учётом сложности") && preview.Contains(expectedRange),
                            "Preview не содержит фактически масштабированный эффект для " + Difficulties[i] +
                            ". Ожидался фрагмент [" + expectedRange + "], получено [" + preview + "]");
                    }
                    else
                    {
                        AssertEqual(choice.Preview ?? string.Empty, preview,
                            "Без изменения эффекта сложность не должна дописывать preview для " + Difficulties[i]);
                    }
                    AssertEqual(rngState, engine.State.RngState, "Preview изменил RNG state");
                    AssertEqual(before, JsonUtility.ToJson(engine.State, false), "Preview изменил состояние для " + Difficulties[i]);
                }
            }));
            report.regression_tests.Add(RunRegression("GetChoicePreview.NullPreviewText", delegate
            {
                CampaignEngine engine = new CampaignEngine();
                engine.StartNew("USA", 12201, DifficultyId.Normal);
                ChoiceDefinition choice = new ChoiceDefinition();
                choice.Id = "synthetic_null_preview";
                choice.Preview = null;
                AssertEqual(string.Empty, engine.GetChoicePreview(choice), "ChoiceDefinition.Preview=null должен безопасно давать пустую строку");
            }));

            report.regression_total = report.regression_tests.Count;
            for (int i = 0; i < report.regression_tests.Count; i++)
            {
                if (report.regression_tests[i].passed)
                    report.regression_passed++;
                else
                    report.regression_failed++;
            }
        }

        private static TestResult RunRegression(string name, Action action)
        {
            TestResult result = new TestResult();
            result.name = name;
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                action();
                result.passed = true;
            }
            catch (Exception exception)
            {
                Exception actual = Unwrap(exception);
                result.exception_type = actual.GetType().FullName;
                result.message = actual.Message;
                result.stack_trace = actual.ToString();
            }
            finally
            {
                stopwatch.Stop();
                result.duration_ms = stopwatch.ElapsedMilliseconds;
            }
            return result;
        }

        private static void RunMatrix(HarnessReport report, string saveRoot)
        {
            MatrixSummary summary = report.matrix;
            for (int countryIndex = 0; countryIndex < Countries.Length; countryIndex++)
            {
                for (int difficultyIndex = 0; difficultyIndex < Difficulties.Length; difficultyIndex++)
                {
                    for (int strategyIndex = 0; strategyIndex < Strategies.Length; strategyIndex++)
                    {
                        int caseIndex = summary.cases.Count;
                        int seed = 200000 + countryIndex * 1000 + difficultyIndex * 100 + strategyIndex * 10 + 7;
                        string tag = "case_" + caseIndex.ToString("000");
                        CampaignPairResult pair = new CampaignPairResult();
                        pair.iso3 = Countries[countryIndex];
                        pair.difficulty = Difficulties[difficultyIndex].ToString();
                        pair.strategy = Strategies[strategyIndex];
                        pair.seed = seed;
                        pair.baseline = RunCampaign(pair.iso3, seed, Difficulties[difficultyIndex], pair.strategy,
                            saveRoot, tag + "_base", false, 0);
                        pair.replay = RunCampaign(pair.iso3, seed, Difficulties[difficultyIndex], pair.strategy,
                            saveRoot, tag + "_replay", false, 0);
                        pair.save_load_replay = RunCampaign(pair.iso3, seed, Difficulties[difficultyIndex], pair.strategy,
                            saveRoot, tag + "_save_load", true, Math.Max(1, pair.baseline.commands / 2));

                        List<string> errors = new List<string>();
                        if (!pair.baseline.passed)
                            errors.Add("baseline: " + pair.baseline.failure_reason);
                        if (!pair.replay.passed)
                            errors.Add("replay: " + pair.replay.failure_reason);
                        if (pair.replay.trace_text != pair.baseline.trace_text)
                            errors.Add("replay trace отличается от baseline");
                        if (pair.replay.full_state_sha256 != pair.baseline.full_state_sha256)
                            errors.Add("replay full state SHA-256 отличается от baseline");
                        if (!pair.save_load_replay.passed)
                            errors.Add("save/load replay: " + pair.save_load_replay.failure_reason);
                        if (!pair.save_load_replay.save_load_performed || !pair.save_load_replay.save_load_canonical_match)
                            errors.Add("save/load midpoint canonical round-trip не подтверждён");
                        if (pair.save_load_replay.trace_text != pair.baseline.trace_text)
                            errors.Add("save/load replay trace отличается от baseline");
                        if (pair.save_load_replay.canonical_state_sha256 != pair.baseline.canonical_state_sha256)
                            errors.Add("save/load replay canonical state SHA-256 отличается от baseline");

                        pair.comparison_error = string.Join(" | ", errors.ToArray());
                        pair.passed = errors.Count == 0;
                        if (!pair.passed)
                        {
                            AppendFailureTrace(pair.baseline);
                            AppendFailureTrace(pair.replay);
                            AppendFailureTrace(pair.save_load_replay);
                        }
                        summary.cases.Add(pair);
                    }
                }
            }

            summary.pairs_total = summary.cases.Count;
            summary.campaigns_total = summary.cases.Count;
            summary.replays_total = summary.cases.Count;
            summary.save_load_total = summary.cases.Count;
            for (int i = 0; i < summary.cases.Count; i++)
            {
                CampaignPairResult pair = summary.cases[i];
                if (pair.baseline.passed) summary.campaigns_passed++; else summary.campaigns_failed++;
                bool replayPassed = pair.replay.passed && pair.replay.trace_text == pair.baseline.trace_text &&
                    pair.replay.full_state_sha256 == pair.baseline.full_state_sha256;
                if (replayPassed) summary.replays_passed++; else summary.replays_failed++;
                bool saveLoadPassed = pair.save_load_replay.passed && pair.save_load_replay.save_load_performed &&
                    pair.save_load_replay.save_load_canonical_match && pair.save_load_replay.trace_text == pair.baseline.trace_text &&
                    pair.save_load_replay.canonical_state_sha256 == pair.baseline.canonical_state_sha256;
                if (saveLoadPassed) summary.save_load_passed++; else summary.save_load_failed++;
                if (pair.passed) summary.pairs_passed++; else summary.pairs_failed++;
                AccumulateDiagnostics(summary, pair.baseline);
                AccumulateDiagnostics(summary, pair.replay);
                AccumulateDiagnostics(summary, pair.save_load_replay);
                AddEnding(summary, pair.baseline.ending_id, pair.baseline.is_victory);
            }
            summary.victory_count = 0;
            for (int i = 0; i < summary.endings.Count; i++)
                summary.victory_count += summary.endings[i].victories;
            summary.passed = summary.pairs_total == 72 && summary.pairs_failed == 0 &&
                summary.campaigns_failed == 0 && summary.replays_failed == 0 && summary.save_load_failed == 0;
        }

        private static CampaignResult RunCampaign(string iso3, int seed, DifficultyId difficulty, string strategy,
            string saveRoot, string tag, bool useMidpointSaveLoad, int midpointCommand)
        {
            CampaignResult result = new CampaignResult();
            StringBuilder trace = new StringBuilder();
            CampaignEngine engine = null;
            try
            {
                string saveDirectory = Path.Combine(saveRoot, tag);
                engine = new CampaignEngine(new SaveService(saveDirectory));
                engine.StartNew(iso3, seed, difficulty);
                bool midpointDone = false;
                while (!engine.State.IsFinished && result.commands < CommandLimit)
                {
                    if (useMidpointSaveLoad && !midpointDone && result.commands >= midpointCommand)
                    {
                        result.save_load_performed = true;
                        result.save_load_slot = "midpoint";
                        string beforeLoad = CanonicalHash(engine.State);
                        string saveReason;
                        if (!engine.Save(result.save_load_slot, out saveReason))
                            throw new InvalidOperationException("Midpoint Save отклонён: " + saveReason);
                        CampaignEngine loaded = new CampaignEngine(new SaveService(saveDirectory));
                        if (!loaded.Load(result.save_load_slot, out saveReason))
                            throw new InvalidOperationException("Midpoint Load отклонён: " + saveReason);
                        string afterLoad = CanonicalHash(loaded.State);
                        result.save_load_canonical_match = beforeLoad == afterLoad;
                        if (!result.save_load_canonical_match)
                            throw new InvalidOperationException("Midpoint Load изменил canonical state hash.");
                        engine = loaded;
                        midpointDone = true;
                    }

                    EventDefinition current;
                    if (engine.TryGetCurrentEvent(out current))
                    {
                        List<ChoiceDefinition> available = new List<ChoiceDefinition>();
                        result.blocked_reasons.Clear();
                        for (int i = 0; i < current.Choices.Count; i++)
                        {
                            ChoiceDefinition choice = current.Choices[i];
                            string availabilityReason;
                            bool canApply = engine.CanAfford(choice, out availabilityReason);
                            string unavailable = engine.GetChoiceUnavailableReason(choice.Id);
                            if (canApply != string.IsNullOrEmpty(unavailable))
                                throw new InvalidOperationException("CanAfford/GetChoiceUnavailableReason расходятся для " + current.Id + "/" + choice.Id);
                            if (canApply)
                                available.Add(choice);
                            else
                                result.blocked_reasons.Add(choice.Id + ": " + availabilityReason);
                        }
                        if (available.Count == 0)
                        {
                            result.all_choices_blocked = true;
                            result.blocked_event_id = current.Id;
                            result.status = "soft_lock_all_choices_blocked";
                            result.failure_reason = "Нет доступных вариантов у " + current.Id;
                            break;
                        }

                        ChoiceDefinition selected = ChooseChoice(engine, available, strategy, current.Id);
                        string before = ProgressSignature(engine.State);
                        result.commands++;
                        string reason;
                        bool applied = engine.ApplyChoice(selected.Id, out reason);
                        AppendTrace(trace, result.commands, before, "choice", current.Id + "/" + selected.Id,
                            applied ? "ok" : "rejected:" + reason, engine.State);
                        if (!applied)
                        {
                            result.status = "choice_rejected_after_can_afford";
                            result.failure_reason = current.Id + "/" + selected.Id + ": " + reason;
                            break;
                        }
                        if (before == ProgressSignature(engine.State))
                        {
                            result.no_progress = true;
                            result.status = "no_progress_after_choice";
                            result.failure_reason = current.Id + "/" + selected.Id + " не изменил контрольную сигнатуру";
                            break;
                        }
                        continue;
                    }

                    if (engine.State.PendingEventIds.Count > 0)
                    {
                        result.unknown_pending_event = true;
                        result.status = "soft_lock_unknown_pending_event";
                        result.failure_reason = "Неизвестный pending event: " + engine.State.PendingEventIds[0];
                        break;
                    }

                    if (engine.State.EconomicActionsUsed == 0)
                    {
                        CountryState player = engine.State.GetPlayer();
                        if (player.Treasury <= 10 && engine.State.EmergencyReserveRemaining > 0)
                        {
                            string before = ProgressSignature(engine.State);
                            result.commands++;
                            string reserveReason;
                            bool reserved = engine.UseEmergencyReserve(out reserveReason);
                            AppendTrace(trace, result.commands, before, "reserve", "emergency",
                                reserved ? "ok" : "rejected:" + reserveReason, engine.State);
                            if (!reserved)
                            {
                                result.status = "reserve_rejected_after_gate";
                                result.failure_reason = reserveReason;
                                break;
                            }
                            if (before == ProgressSignature(engine.State))
                            {
                                result.no_progress = true;
                                result.status = "no_progress_after_reserve";
                                result.failure_reason = "Резерв не изменил контрольную сигнатуру";
                                break;
                            }
                            continue;
                        }

                        string actionId = ChooseEconomicAction(engine, strategy);
                        if (!string.IsNullOrEmpty(actionId))
                        {
                            string before = ProgressSignature(engine.State);
                            result.commands++;
                            string actionReason;
                            bool performed = engine.PerformEconomicAction(actionId, out actionReason);
                            AppendTrace(trace, result.commands, before, "economic", actionId,
                                performed ? "ok" : "rejected:" + actionReason, engine.State);
                            if (!performed)
                            {
                                result.status = "economic_rejected_after_can_afford";
                                result.failure_reason = actionId + ": " + actionReason;
                                break;
                            }
                            result.economic_action_count++;
                            if (before == ProgressSignature(engine.State))
                            {
                                result.no_progress = true;
                                result.status = "no_progress_after_economic_action";
                                result.failure_reason = actionId + " не изменил контрольную сигнатуру";
                                break;
                            }
                            continue;
                        }
                    }

                    string missionReason;
                    if (engine.State.Act == 8 && engine.CanLaunchLunarMission(out missionReason))
                    {
                        string before = ProgressSignature(engine.State);
                        result.commands++;
                        bool launched = engine.LaunchLunarMission(out missionReason);
                        AppendTrace(trace, result.commands, before, "mission", "lunar",
                            launched ? "ok" : "rejected:" + missionReason, engine.State);
                        if (!launched)
                        {
                            result.status = "mission_rejected_after_can_launch";
                            result.failure_reason = missionReason;
                            break;
                        }
                        if (before == ProgressSignature(engine.State))
                        {
                            result.no_progress = true;
                            result.status = "no_progress_after_mission";
                            result.failure_reason = "Миссия не изменила контрольную сигнатуру";
                            break;
                        }
                        continue;
                    }

                    string monthBefore = ProgressSignature(engine.State);
                    result.commands++;
                    string advanceReason;
                    bool advanced = engine.AdvanceMonth(out advanceReason);
                    AppendTrace(trace, result.commands, monthBefore, "month", "advance",
                        advanced ? "ok" : "rejected:" + advanceReason, engine.State);
                    if (!advanced)
                    {
                        result.status = "advance_rejected_without_pending_event";
                        result.failure_reason = advanceReason;
                        break;
                    }
                    if (monthBefore == ProgressSignature(engine.State))
                    {
                        result.no_progress = true;
                        result.status = "no_progress_after_advance";
                        result.failure_reason = "AdvanceMonth не изменил контрольную сигнатуру";
                        break;
                    }
                }

                if (!engine.State.IsFinished && result.commands >= CommandLimit && string.IsNullOrEmpty(result.failure_reason))
                {
                    result.status = "command_limit_without_finish";
                    result.failure_reason = "Достигнут лимит " + CommandLimit + " команд без финала";
                }
                FillFinalResult(result, engine.State);
                if (string.IsNullOrEmpty(result.failure_reason))
                {
                    result.status = engine.State.IsFinished ? "finished" : "not_finished";
                    if (!engine.State.IsFinished)
                        result.failure_reason = "Цикл остановлен без финала";
                    else if (string.IsNullOrEmpty(engine.State.EndingId))
                        result.failure_reason = "IsFinished=true, но EndingId пуст";
                }
                result.passed = engine.State.IsFinished && !string.IsNullOrEmpty(engine.State.EndingId) &&
                    string.IsNullOrEmpty(result.exception) && !result.all_choices_blocked &&
                    !result.unknown_pending_event && !result.no_progress &&
                    result.status == "finished";
            }
            catch (Exception exception)
            {
                Exception actual = Unwrap(exception);
                result.exception_type = actual.GetType().FullName;
                result.exception = actual.Message;
                result.stack_trace = actual.ToString();
                result.status = "exception";
                result.failure_reason = actual.ToString();
                result.passed = false;
                if (engine != null && engine.State != null)
                    FillFinalResult(result, engine.State);
            }
            result.trace_text = trace.ToString();
            result.trace_sha256 = Sha256(result.trace_text);
            if (!result.passed)
                result.trace_on_failure = result.trace_text;
            return result;
        }

        private static void FillFinalResult(CampaignResult result, CampaignState state)
        {
            result.month = state.Month;
            result.act = state.Act;
            result.is_finished = state.IsFinished;
            result.is_victory = state.IsVictory;
            result.ending_id = state.EndingId ?? string.Empty;
            result.ending_reason = state.EndingReason ?? string.Empty;
            result.decision_count = state.ChoiceHistory.Count;
            result.mission_attempted = state.Mission != null && state.Mission.Attempted;
            result.full_state_sha256 = Sha256(JsonUtility.ToJson(state, false));
            result.canonical_state_sha256 = CanonicalHash(state);
        }

        private static ChoiceDefinition ChooseChoice(CampaignEngine engine, List<ChoiceDefinition> available,
            string strategy, string eventId)
        {
            List<ChoiceDefinition> safe = new List<ChoiceDefinition>();
            for (int i = 0; i < available.Count; i++)
            {
                if (AvoidsImmediateFailure(engine, available[i]))
                    safe.Add(available[i]);
            }
            List<ChoiceDefinition> candidates = safe.Count > 0 ? safe : available;
            ChoiceDefinition best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                ChoiceDefinition choice = candidates[i];
                int score = ScoreChoice(engine.State, choice, strategy);
                string tieKey = engine.State.PlayerIso3 + "|" + engine.State.Seed + "|" + strategy + "|" +
                    engine.State.Month + "|" + eventId + "|" + choice.Id;
                score = score * 1024 + (int)(StableHash(tieKey) % 1024u);
                if (best == null || score > bestScore ||
                    (score == bestScore && string.CompareOrdinal(choice.Id, best.Id) < 0))
                {
                    best = choice;
                    bestScore = score;
                }
            }
            return best;
        }

        private static bool AvoidsImmediateFailure(CampaignEngine engine, ChoiceDefinition choice)
        {
            CountryState player = engine.State.GetPlayer();
            int legitimacy = player.Legitimacy;
            int cohesion = player.Cohesion;
            int tension = engine.State.GlobalTension;
            DifficultyModifiers modifiers = DifficultyCatalog.Get(DifficultiesFromState(engine.State)).Modifiers;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect effect = choice.Effects[i];
                if (effect.DelayMonths != 0)
                    continue;
                int minimum = effect.Min;
                int maximum = effect.Max;
                if (effect.Operation == "add" && effect.Target != "country.treasury")
                {
                    if (minimum < 0) minimum = modifiers.ScaleCrisisStatPenalty(minimum);
                    if (maximum < 0) maximum = modifiers.ScaleCrisisStatPenalty(maximum);
                }
                int value = effect.Operation == "set" ? maximum : minimum;
                if (effect.Target == "country.legitimacy")
                    legitimacy = effect.Operation == "set" ? value : legitimacy + value;
                else if (effect.Target == "country.cohesion")
                    cohesion = effect.Operation == "set" ? value : cohesion + value;
                else if (effect.Target == "run.global_tension")
                    tension = effect.Operation == "set" ? value : tension + value;
            }
            return legitimacy > 0 && cohesion > 0 && tension < 100;
        }

        private static DifficultyId DifficultiesFromState(CampaignState state)
        {
            DifficultyDefinition definition;
            if (DifficultyCatalog.TryGet(state.DifficultyId, out definition))
                return definition.Id;
            return DifficultyId.Normal;
        }

        private static int ScoreChoice(CampaignState state, ChoiceDefinition choice, string strategy)
        {
            int score = 0;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect effect = choice.Effects[i];
                if (effect.DelayMonths != 0)
                    continue;
                if (effect.Target.StartsWith("flags.", StringComparison.Ordinal))
                {
                    score += FlagScore(effect.Target.Substring(6), strategy, effect.Operation != "remove");
                    continue;
                }
                if (effect.Target.StartsWith("event.", StringComparison.Ordinal) ||
                    effect.Target.StartsWith("coalition.", StringComparison.Ordinal))
                    continue;
                score += TargetWeight(effect.Target, strategy) * (effect.Min + effect.Max);
            }
            return score;
        }

        private static int FlagScore(string flag, string strategy, bool enabled)
        {
            int score = 0;
            if (flag == "ai_safety_verified" || flag == "ai_governance" || flag == "ai_open_standard") score = 30;
            if (flag == "ai_safety_debt" || flag == "critical_ai_debt") score = -45;
            if (flag == "own_lunar_module" || flag == "own_lunar_architecture" || flag == "lunar_leader") score = 35;
            if (flag == "scientific_credit" || flag == "lunar_equal_role") score = 20;
            if (flag == "strategic_autonomy" || flag == "trade_compact" || flag == "trade_diversification") score = 15;
            if (strategy == "research_space" && (flag.Contains("lunar") || flag.Contains("research") || flag.Contains("ai_"))) score += 20;
            if (strategy == "industry_economy" && (flag.Contains("trade") || flag.Contains("autonomy"))) score += 20;
            return enabled ? score : -score;
        }

        private static int TargetWeight(string target, string strategy)
        {
            if (target == "run.global_tension") return -4;
            if (target == "run.ai_race") return strategy == "research_space" ? 0 : -1;
            if (target == "run.lunar_readiness") return strategy == "research_space" ? 6 : 3;
            if (target == "country.treasury") return strategy == "industry_economy" ? 3 : 2;
            if (target == "country.industry") return strategy == "industry_economy" ? 6 : 3;
            if (target == "country.research" || target == "country.lunar_program")
                return strategy == "research_space" ? 6 : 3;
            if (target == "country.energy") return strategy == "industry_economy" ? 4 : 3;
            if (target == "country.cohesion" || target == "country.legitimacy") return 3;
            if (target == "country.influence" || target == "country.defense") return 2;
            if (target.StartsWith("relations.", StringComparison.Ordinal)) return 1;
            return 0;
        }

        private static string ChooseEconomicAction(CampaignEngine engine, string strategy)
        {
            IReadOnlyList<ActionDefinition> actions = engine.GetEconomicActions();
            ActionDefinition best = null;
            int bestScore = int.MinValue;
            CountryState player = engine.State.GetPlayer();
            for (int i = 0; i < actions.Count; i++)
            {
                ActionDefinition action = actions[i];
                string reason;
                if (!engine.CanAfford(action.Id, out reason))
                    continue;
                int score = 0;
                for (int effectIndex = 0; effectIndex < action.Effects.Count; effectIndex++)
                {
                    Effect effect = action.Effects[effectIndex];
                    score += TargetWeight(effect.Target, strategy) * (effect.Min + effect.Max);
                }
                score -= action.TreasuryCost * TargetWeight("country.treasury", strategy);
                if (action.Id == "energy" && player.Energy < 45) score += 10000 + (45 - player.Energy) * 100;
                if (action.Id == "welfare" && (player.Cohesion < 45 || player.Legitimacy < 40))
                    score += 12000 + Math.Max(45 - player.Cohesion, 40 - player.Legitimacy) * 100;
                if (strategy == "industry_economy" && action.Id == "industry") score += 250;
                if (strategy == "research_space" && (action.Id == "research" || action.Id == "space")) score += 250;
                if (engine.State.Act >= 6 && action.Id == "space") score += 200;
                string tieKey = engine.State.PlayerIso3 + "|" + engine.State.Seed + "|" + strategy + "|economic|" +
                    engine.State.Month + "|" + action.Id;
                score = score * 1024 + (int)(StableHash(tieKey) % 1024u);
                if (best == null || score > bestScore ||
                    (score == bestScore && string.CompareOrdinal(action.Id, best.Id) < 0))
                {
                    best = action;
                    bestScore = score;
                }
            }
            return best == null ? null : best.Id;
        }

        private static string ProgressSignature(CampaignState state)
        {
            CountryState player = state.GetPlayer();
            StringBuilder value = new StringBuilder();
            value.Append(state.Month).Append('|').Append(state.Act).Append('|').Append(state.RngState).Append('|')
                .Append(state.EconomicActionsUsed).Append('|').Append(state.PendingEventIds.Count).Append('|')
                .Append(state.CompletedEventIds.Count).Append('|').Append(state.ChoiceHistory.Count).Append('|')
                .Append(state.ScheduledEffects.Count).Append('|').Append(state.ScheduledEvents.Count).Append('|')
                .Append(state.GlobalTension).Append('|').Append(state.AiRace).Append('|').Append(state.LunarReadiness).Append('|')
                .Append(state.IsFinished).Append('|').Append(state.Mission.Attempted).Append('|')
                .Append(player.Treasury).Append('|').Append(player.Legitimacy).Append('|').Append(player.Cohesion).Append('|')
                .Append(player.Industry).Append('|').Append(player.Energy).Append('|').Append(player.Research).Append('|')
                .Append(player.Defense).Append('|').Append(player.Influence).Append('|').Append(player.LunarProgram);
            return value.ToString();
        }

        private static void AppendTrace(StringBuilder trace, int command, string before, string kind,
            string target, string outcome, CampaignState state)
        {
            trace.Append(command.ToString("000")).Append('|').Append(before).Append('|').Append(kind).Append('|')
                .Append(target).Append('|').Append(outcome).Append(" => ").Append(ProgressSignature(state)).AppendLine();
        }

        private static string CanonicalHash(CampaignState state)
        {
            string fullJson = JsonUtility.ToJson(state, false);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(fullJson);
            copy.Log = new List<LogEntry>();
            return Sha256(JsonUtility.ToJson(copy, false));
        }

        private static uint StableHash(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
            uint hash = 2166136261u;
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= 16777619u;
            }
            return hash;
        }

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(new UTF8Encoding(false).GetBytes(text ?? string.Empty));
                StringBuilder result = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    result.Append(hash[i].ToString("x2"));
                return result.ToString();
            }
        }

        private static ChoiceDefinition FindChoice(EventDefinition definition, string id)
        {
            if (definition == null) return null;
            for (int i = 0; i < definition.Choices.Count; i++)
                if (definition.Choices[i].Id == id) return definition.Choices[i];
            return null;
        }

        private static void AppendFailureTrace(CampaignResult result)
        {
            if (string.IsNullOrEmpty(result.trace_on_failure))
                result.trace_on_failure = result.trace_text ?? string.Empty;
        }

        private static void AccumulateDiagnostics(MatrixSummary summary, CampaignResult result)
        {
            if (result.all_choices_blocked) summary.all_choices_blocked_count++;
            if (result.unknown_pending_event) summary.unknown_pending_event_count++;
            if (result.no_progress) summary.no_progress_count++;
            if (!string.IsNullOrEmpty(result.exception)) summary.exception_count++;
        }

        private static void AddEnding(MatrixSummary summary, string endingId, bool victory)
        {
            string key = endingId ?? string.Empty;
            EndingCount ending = null;
            for (int i = 0; i < summary.endings.Count; i++)
                if (summary.endings[i].ending_id == key) ending = summary.endings[i];
            if (ending == null)
            {
                ending = new EndingCount();
                ending.ending_id = key;
                summary.endings.Add(ending);
            }
            ending.count++;
            if (victory) ending.victories++;
        }

        private static Exception Unwrap(Exception exception)
        {
            TargetInvocationException invocation = exception as TargetInvocationException;
            return invocation != null && invocation.InnerException != null ? invocation.InnerException : exception;
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void AssertEqual(string expected, string actual, string message)
        {
            if (expected != actual)
                throw new InvalidOperationException(message + ". Expected=" + expected + "; Actual=" + actual);
        }

        private static void AssertEqual(int expected, int actual, string message)
        {
            if (expected != actual)
                throw new InvalidOperationException(message + ". Expected=" + expected + "; Actual=" + actual);
        }
    }
}
