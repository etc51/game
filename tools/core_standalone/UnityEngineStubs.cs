using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

// Минимальная standalone-совместимость только для компиляции и логических прогонов Core.
// Это не эмуляция Unity Engine и не проверка бинарной/сериализационной parity с Unity.
namespace UnityEngine
{
    public static class Application
    {
        private static string _persistentDataPath;

        public static string persistentDataPath
        {
            get
            {
                if (_persistentDataPath == null)
                {
                    string baseDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    _persistentDataPath = Path.Combine(baseDirectory, "unity_stub_data");
                }
                return _persistentDataPath;
            }
        }
    }

    public static class JsonUtility
    {
        public static string ToJson(object obj)
        {
            return ToJson(obj, false);
        }

        public static string ToJson(object obj, bool prettyPrint)
        {
            if (obj == null)
                return "null";

            DataContractJsonSerializer serializer = new DataContractJsonSerializer(obj.GetType());
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, obj);
                string json = Encoding.UTF8.GetString(stream.ToArray());
                return prettyPrint ? PrettyPrint(json) : json;
            }
        }

        public static T FromJson<T>(string json)
        {
            if (json == null)
                throw new ArgumentNullException("json");

            // DataContractJsonSerializer требует все открытые поля [Serializable]-DTO,
            // а Unity JsonUtility оставляет отсутствующие поля со значениями по умолчанию.
            // Восполняем только отсутствующие корневые поля из нового экземпляра T.
            json = AddMissingRootFields<T>(json);
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            byte[] bytes = new UTF8Encoding(false).GetBytes(json);
            using (MemoryStream stream = new MemoryStream(bytes, false))
                return (T)serializer.ReadObject(stream);
        }

        private static string AddMissingRootFields<T>(string json)
        {
            int root = json.IndexOf('{');
            if (root < 0)
                return json;

            T defaults = Activator.CreateInstance<T>();
            List<string> additions = new List<string>();
            FieldInfo[] fields = typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                string memberPattern = "\\\"" + Regex.Escape(field.Name) + "\\\"\\s*:";
                if (Regex.IsMatch(json, memberPattern))
                    continue;

                object value = field.GetValue(defaults);
                DataContractJsonSerializer valueSerializer = new DataContractJsonSerializer(field.FieldType);
                using (MemoryStream stream = new MemoryStream())
                {
                    valueSerializer.WriteObject(stream, value);
                    additions.Add("\"" + field.Name + "\":" + Encoding.UTF8.GetString(stream.ToArray()));
                }
            }

            if (additions.Count == 0)
                return json;
            string separator = json.IndexOf('}', root + 1) == root + 1 ? string.Empty : ",";
            return json.Insert(root + 1, string.Join(",", additions.ToArray()) + separator);
        }

        private static string PrettyPrint(string json)
        {
            StringBuilder output = new StringBuilder(json.Length * 2);
            bool inString = false;
            bool escaped = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char value = json[i];
                if (inString)
                {
                    output.Append(value);
                    if (escaped)
                        escaped = false;
                    else if (value == '\\')
                        escaped = true;
                    else if (value == '"')
                        inString = false;
                    continue;
                }

                if (value == '"')
                {
                    inString = true;
                    output.Append(value);
                }
                else if (value == '{' || value == '[')
                {
                    output.Append(value);
                    char closing = value == '{' ? '}' : ']';
                    if (i + 1 >= json.Length || json[i + 1] != closing)
                    {
                        indent++;
                        AppendNewLine(output, indent);
                    }
                }
                else if (value == '}' || value == ']')
                {
                    char opening = value == '}' ? '{' : '[';
                    if (i > 0 && json[i - 1] != opening)
                    {
                        indent--;
                        AppendNewLine(output, indent);
                    }
                    output.Append(value);
                }
                else if (value == ',')
                {
                    output.Append(value);
                    AppendNewLine(output, indent);
                }
                else if (value == ':')
                {
                    output.Append(": ");
                }
                else
                {
                    output.Append(value);
                }
            }
            return output.ToString();
        }

        private static void AppendNewLine(StringBuilder output, int indent)
        {
            output.AppendLine();
            output.Append(new string(' ', indent * 2));
        }
    }
}
