using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;

namespace SovereignVector.ModuleStandalone
{
    [Serializable]
    public sealed class StandaloneTestCase
    {
        public string Id;
        public bool Passed;
        public string Message;
        public string ExceptionType;
        public string StackTrace;
    }

    [Serializable]
    public sealed class StandaloneModuleResult
    {
        public string Module;
        public bool RunAllInvoked;
        public bool RunAllCompleted;
        public string RunAllExceptionType;
        public string RunAllMessage;
        public string RunAllStackTrace;
        public int RunAllTotal = -1;
        public int RunAllPassed = -1;
        public int RunAllFailed = -1;
        public List<StandaloneTestCase> RunAllTests = new List<StandaloneTestCase>();
        public int DiagnosticTotal;
        public int DiagnosticPassed;
        public int DiagnosticFailed;
        public List<StandaloneTestCase> DiagnosticTests = new List<StandaloneTestCase>();
        public StandaloneTestCase ContractProbe;

        public void Write(string path)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(StandaloneModuleResult));
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                serializer.WriteObject(stream, this);
        }
    }

    public static class StandaloneTestHarness
    {
        public static void RunVoidRunAll(Action action, StandaloneModuleResult result)
        {
            result.RunAllInvoked = true;
            try
            {
                action();
                result.RunAllCompleted = true;
            }
            catch (Exception exception)
            {
                CaptureException(exception, out result.RunAllExceptionType, out result.RunAllMessage, out result.RunAllStackTrace);
            }
        }

        public static void RunDeclaredStaticTests(Type type, string[] names, bool publicMethods, StandaloneModuleResult result)
        {
            BindingFlags visibility = publicMethods ? BindingFlags.Public : BindingFlags.NonPublic;
            for (int i = 0; i < names.Length; i++)
            {
                StandaloneTestCase test = new StandaloneTestCase { Id = names[i] };
                try
                {
                    MethodInfo method = type.GetMethod(names[i], BindingFlags.Static | visibility);
                    if (method == null)
                        throw new MissingMethodException(type.FullName, names[i]);
                    method.Invoke(null, null);
                    test.Passed = true;
                    test.Message = "OK";
                }
                catch (Exception exception)
                {
                    CaptureException(exception, out test.ExceptionType, out test.Message, out test.StackTrace);
                }
                result.DiagnosticTests.Add(test);
            }
            result.DiagnosticTotal = result.DiagnosticTests.Count;
            for (int i = 0; i < result.DiagnosticTests.Count; i++)
            {
                if (result.DiagnosticTests[i].Passed) result.DiagnosticPassed++;
                else result.DiagnosticFailed++;
            }
        }

        public static StandaloneTestCase RunProbe(string id, Action probe)
        {
            StandaloneTestCase result = new StandaloneTestCase { Id = id };
            try
            {
                probe();
                result.Passed = true;
                result.Message = "OK";
            }
            catch (Exception exception)
            {
                CaptureException(exception, out result.ExceptionType, out result.Message, out result.StackTrace);
            }
            return result;
        }

        public static void CaptureException(Exception exception, out string type, out string message, out string stack)
        {
            TargetInvocationException invocation = exception as TargetInvocationException;
            Exception actual = invocation != null && invocation.InnerException != null ? invocation.InnerException : exception;
            type = actual.GetType().FullName;
            message = actual.Message;
            stack = actual.StackTrace ?? string.Empty;
        }

        public static int ExitCode(StandaloneModuleResult result)
        {
            bool probePassed = result.ContractProbe == null || result.ContractProbe.Passed;
            return result.RunAllCompleted && result.RunAllFailed == 0 && result.DiagnosticFailed == 0 && probePassed ? 0 : 1;
        }

        public static void PrintSummary(StandaloneModuleResult result)
        {
            Console.WriteLine(result.Module + ": RunAllCompleted=" + result.RunAllCompleted +
                ", RunAllFailed=" + result.RunAllFailed +
                ", Diagnostic=" + result.DiagnosticPassed + "/" + result.DiagnosticTotal +
                ", DiagnosticFailed=" + result.DiagnosticFailed);
        }
    }
}
