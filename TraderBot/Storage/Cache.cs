using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using Trader.Models;

namespace Trader.Storage {
    public class Cache {
        public static T GetIfAbsentSet<T>(string aKey, Func<T> aFunc, DateTime? anExpirationDate) where T : class {
            try {
                var value = Get<T>(aKey);
                if (value != null) return value;
                value = aFunc();
                Set(aKey, value, anExpirationDate);
                return value;
            } catch {
                return default;
            }
        }

        public static T Get<T>(string aKey) where T : class {
            var cachedObject = GetCachedObject(aKey);
            if (cachedObject != null)
                return DeserializeFromXml<T>(cachedObject.Value);
            return default;
        }

        public static void Set<T>(string aKey, T aValue, DateTime? anExpirationDate) => SqlHelper.Insert(new MemCache {
            Key = aKey,
            ExpirationDate = anExpirationDate,
            Value = SerializeToXml(aValue)
        });

        private static string SerializeToXml<T>(T anObject) {
            var xmlSerializer = new XmlSerializer(typeof(T));
            using (var sww = new StringWriter()) {
                using (var writer = XmlWriter.Create(sww)) {
                    xmlSerializer.Serialize(writer, anObject);
                    return sww.ToString();
                }
            }
        }

        private static T DeserializeFromXml<T>(string anXmlString)
            where T : class {
            var xmlSerializer = new XmlSerializer(typeof(T));
            using (var sr = new StringReader(anXmlString)) {
                return (T) xmlSerializer.Deserialize(sr);
            }
        }

        private static MemCache GetCachedObject(string aKey) => SqlHelper.FindWhere<MemCache>(new[] {"*"}, new[] {Clause.New("key", aKey, Operators.ComparisonOperators.Equal)}).FirstOrDefault();
    }
}