using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Game.Core.Ports;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Systems.Persistence
{
    /// <summary>JSON text to and from the plain tree the core understands.</summary>
    static class JsonTree
    {
        /// <summary>Whole numbers up to here come back from a double exactly.</summary>
        const double Exact = 9007199254740992.0;

        /// <summary>Null for text that is not one JSON value.</summary>
        public static object Parse(string text)
        {
            try
            {
                using (var reader = new JsonTextReader(new StringReader(text))
                    { DateParseHandling = DateParseHandling.None, Culture = CultureInfo.InvariantCulture })
                {
                    var token = JToken.ReadFrom(reader);
                    return reader.Read() ? null : Plain(token);
                }
            }
            catch (JsonException) { return null; }
            catch (OverflowException) { return null; }
        }

        public static string Write(object tree) => JsonConvert.SerializeObject(tree);

        static object Plain(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Object:
                    var map = new Dictionary<string, object>();
                    foreach (var property in (JObject)token) map[property.Key] = Plain(property.Value);
                    return map;
                case JTokenType.Array:
                    var list = new List<object>();
                    foreach (var item in (JArray)token) list.Add(Plain(item));
                    return list;
                case JTokenType.Integer:
                    return ((JValue)token).Value is long whole ? whole : (object)(double)token;
                case JTokenType.Float:
                    var real = (double)token;
                    return real == Math.Floor(real) && Math.Abs(real) <= Exact ? (long)real : (object)real;
                case JTokenType.Boolean: return (bool)token;
                case JTokenType.String: return (string)token;
                default: return null;
            }
        }
    }

    /// <summary>{schemaVersion, savedAtUtc, checksum, payload}, where payload is itself JSON
    /// text, so the checksum covers exact characters. It detects damage, not editing.</summary>
    public sealed class JsonProfileSerializer : IProfileSerializer
    {
        public byte[] Encode(int schemaVersion, double savedAtUtc, Dictionary<string, object> payload)
        {
            var text = JsonTree.Write(payload);
            var saved = DateTimeOffset.FromUnixTimeSeconds((long)savedAtUtc).UtcDateTime
                .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            return Encoding.UTF8.GetBytes(JsonTree.Write(new Dictionary<string, object>
            {
                { "schemaVersion", schemaVersion },
                { "savedAtUtc", saved },
                { "checksum", Checksum(schemaVersion, text) },
                { "payload", text },
            }));
        }

        public ProfileEnvelope TryDecode(byte[] bytes)
        {
            if (!(JsonTree.Parse(Encoding.UTF8.GetString(bytes)) is Dictionary<string, object> outer)) return null;
            outer.TryGetValue("schemaVersion", out var version);
            outer.TryGetValue("payload", out var text);
            outer.TryGetValue("checksum", out var checksum);
            if (!(version is long number && number >= 1 && number <= int.MaxValue && text is string payload)) return null;
            if (!(checksum is string sum && sum == Checksum((int)number, payload))) return null;
            return JsonTree.Parse(payload) is Dictionary<string, object> content
                ? new ProfileEnvelope((int)number, content)
                : null;
        }

        static string Checksum(int version, string payload)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(version + "\n" + payload));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
