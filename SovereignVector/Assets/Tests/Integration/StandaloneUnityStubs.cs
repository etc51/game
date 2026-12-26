#if INTEGRATION_SELF_TEST_MAIN
using System;

// Только для standalone csc: production Unity API здесь не реализуется и не вызывается тестами.
namespace UnityEngine
{
    public static class Application
    {
        public static string persistentDataPath { get { return AppDomain.CurrentDomain.BaseDirectory; } }
    }

    public static class Mathf
    {
        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }

    public static class JsonUtility
    {
        public static string ToJson(object value, bool prettyPrint)
        {
            throw new NotSupportedException("Unity JsonUtility is outside standalone integration tests.");
        }

        public static T FromJson<T>(string json)
        {
            throw new NotSupportedException("Unity JsonUtility is outside standalone integration tests.");
        }
    }
}
#endif
