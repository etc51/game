using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace UnityEngine
{
    // Standalone-only API shim. This is not Unity and does not claim Unity compatibility.
    // It supports the public-field/list DTO subset exercised by HonorsSelfTests.
    public static class JsonUtility
    {
        public static string ToJson(object value, bool prettyPrint)
        {
            if (value == null) throw new ArgumentNullException("value");
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(value.GetType());
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public static T FromJson<T>(string json)
        {
            if (json == null) throw new ArgumentNullException("json");
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using (MemoryStream stream = new MemoryStream(bytes, false))
                return (T)serializer.ReadObject(stream);
        }
    }
}
