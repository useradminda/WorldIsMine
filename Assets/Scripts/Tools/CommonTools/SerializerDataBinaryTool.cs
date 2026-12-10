using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace ZTools
{

    public static class SerializerDataBinaryTool
    {

        private enum FieldType : byte
        {

            Int32 = 1,
            Int64 = 2,
            Float = 3,
            Double = 4,
            String = 5,
            Bool = 6,

            ListInt32 = 10,
            ListString = 11,
            ListVector3 = 12,
            ListCustom = 13,

            CustomClass = 20
        }

        private static readonly HashSet<int> _globalFieldIds = new HashSet<int>();

        public static byte[] Serialize(object obj)
        {
            if (obj == null) throw new ArgumentNullException("序列化对象不能为null");

            ValidateFieldIds(obj.GetType());

            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                SerializeObject(writer, obj);
                return ms.ToArray();
            }
        }

        public static T Deserialize<T>(byte[] data) where T : new()
        {

            ValidateFieldIds(typeof(T));

            using (MemoryStream ms = new MemoryStream(data))
            using (BinaryReader reader = new BinaryReader(ms))
            {
                return (T)DeserializeObject(reader, typeof(T));
            }
        }

        private static void SerializeObject(BinaryWriter writer, object obj)
        {
            if (obj == null) throw new ArgumentNullException("序列化对象不能为null");

            Type objType = obj.GetType();
            FieldType fieldType = GetFieldType(objType);
            writer.Write((byte)fieldType);

            switch (fieldType)
            {

                case FieldType.Int32: writer.Write((int)obj); break;
                case FieldType.Int64: writer.Write((long)obj); break;
                case FieldType.Float: writer.Write((float)obj); break;
                case FieldType.Double: writer.Write((double)obj); break;
                case FieldType.String: writer.Write((string)obj); break;
                case FieldType.Bool: writer.Write((bool)obj); break;

                case FieldType.ListInt32: SerializeList(writer, (List<int>)obj); break;
                case FieldType.ListString: SerializeList(writer, (List<string>)obj); break;

                case FieldType.ListCustom: SerializeCustomList(writer, obj as IList); break;

                case FieldType.CustomClass:
                    SerializeCustomClassWithBase(writer, obj);
                    break;
            }
        }

        private static object DeserializeObject(BinaryReader reader, Type targetType)
        {
            FieldType fieldType = (FieldType)reader.ReadByte();

            switch (fieldType)
            {

                case FieldType.Int32: return reader.ReadInt32();
                case FieldType.Int64: return reader.ReadInt64();
                case FieldType.Float: return reader.ReadSingle();
                case FieldType.Double: return reader.ReadDouble();
                case FieldType.String: return reader.ReadString();
                case FieldType.Bool: return reader.ReadBoolean();

                case FieldType.ListInt32: return DeserializeList<int>(reader);
                case FieldType.ListString: return DeserializeList<string>(reader);

                case FieldType.ListCustom: return DeserializeCustomList(reader, targetType);

                case FieldType.CustomClass:
                    return DeserializeCustomClassWithBase(reader, targetType);
            }

            throw new NotSupportedException($"不支持反序列化类型：{targetType.Name}");
        }

        private static void SerializeCustomClassWithBase(BinaryWriter writer, object obj)
        {
            Type objType = obj.GetType();

            var allFields = GetAllSerializableFieldsWithBase(objType);
            allFields.Sort((a, b) =>
            {
                int idA = a.GetCustomAttribute<SerializerDataFieldAttribute>().FieldId;
                int idB = b.GetCustomAttribute<SerializerDataFieldAttribute>().FieldId;
                return idA.CompareTo(idB);
            });

            writer.Write(allFields.Count);

            foreach (var field in allFields)
            {
                SerializerDataFieldAttribute attr = field.GetCustomAttribute<SerializerDataFieldAttribute>();
                object fieldValue = field.GetValue(obj);

                WriteVarint(writer, attr.FieldId);
                SerializeObject(writer, fieldValue ?? GetDefaultValue(field));
            }
        }

        private static object DeserializeCustomClassWithBase(BinaryReader reader, Type targetType)
        {
            object obj = Activator.CreateInstance(targetType);

            var allFieldMap = GetAllFieldIdMapWithBase(targetType);

            int fieldCount = reader.ReadInt32();
            for (int i = 0; i < fieldCount; i++)
            {
                int fieldId = ReadVarint(reader);
                if (allFieldMap.TryGetValue(fieldId, out FieldInfo field))
                {

                    object fieldValue = DeserializeObject(reader, field.FieldType);
                    field.SetValue(obj, fieldValue ?? GetDefaultValue(field));
                }
                else
                {
                    SkipObject(reader);
                }
            }

            return obj;
        }

        private static List<FieldInfo> GetAllSerializableFieldsWithBase(Type type)
        {
            var fields = new List<FieldInfo>();

            if (type.BaseType != null && type.BaseType != typeof(object))
            {
                fields.AddRange(GetAllSerializableFieldsWithBase(type.BaseType));
            }

            fields.AddRange(GetSerializableFields(type));

            return fields;
        }

        private static Dictionary<int, FieldInfo> GetAllFieldIdMapWithBase(Type type)
        {
            var fieldMap = new Dictionary<int, FieldInfo>();

            if (type.BaseType != null && type.BaseType != typeof(object))
            {
                var baseMap = GetAllFieldIdMapWithBase(type.BaseType);
                foreach (var kvp in baseMap)
                {
                    fieldMap[kvp.Key] = kvp.Value;
                }
            }

            var currentMap = GetFieldIdMap(type);
            foreach (var kvp in currentMap)
            {
                fieldMap[kvp.Key] = kvp.Value;
            }

            return fieldMap;
        }

        private static void ValidateFieldIds(Type type)
        {
            _globalFieldIds.Clear();
            var allFields = GetAllSerializableFieldsWithBase(type);

            foreach (var field in allFields)
            {
                int fieldId = field.GetCustomAttribute<SerializerDataFieldAttribute>().FieldId;
                if (_globalFieldIds.Contains(fieldId))
                {
                    throw new InvalidOperationException($"字段ID冲突：ID={fieldId} 已在 {type.Name} 或其基类中使用");
                }
                _globalFieldIds.Add(fieldId);
            }
        }

        private static List<FieldInfo> GetSerializableFields(Type type)
        {
            var fields = new List<FieldInfo>();
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.GetCustomAttribute<SerializerDataFieldAttribute>() != null)
                    fields.Add(field);
            }
            return fields;
        }

        private static Dictionary<int, FieldInfo> GetFieldIdMap(Type type)
        {
            var map = new Dictionary<int, FieldInfo>();
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var attr = field.GetCustomAttribute<SerializerDataFieldAttribute>();
                if (attr != null) map[attr.FieldId] = field;
            }
            return map;
        }

        private static object GetDefaultValue(FieldInfo field)
        {
            var attr = field.GetCustomAttribute<SerializerDataFieldAttribute>();
            if (attr?.DefaultValue != null) return attr.DefaultValue;
            return GetDefaultValue(field.FieldType);
        }

        private static object GetDefaultValue(Type type)
        {
            if (type.IsValueType) return Activator.CreateInstance(type);
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                return Activator.CreateInstance(type);
            if (type.IsDefined(typeof(SerializableAttribute), false) && HasBinaryField(type))
                return Activator.CreateInstance(type);
            return null;
        }

        private static bool HasBinaryField(Type type)
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.GetCustomAttribute<SerializerDataFieldAttribute>() != null)
                    return true;
            }
            return false;
        }

        private static FieldType GetFieldType(Type type)
        {

            if (type == typeof(int)) return FieldType.Int32;
            if (type == typeof(long)) return FieldType.Int64;
            if (type == typeof(float)) return FieldType.Float;
            if (type == typeof(double)) return FieldType.Double;
            if (type == typeof(string)) return FieldType.String;
            if (type == typeof(bool)) return FieldType.Bool;

            bool isSerializable = type.IsDefined(typeof(SerializableAttribute), false);
            bool hasBinaryField = HasBinaryField(type);

            if (isSerializable && hasBinaryField)
            {
                return FieldType.CustomClass;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                Type elementType = type.GetGenericArguments()[0];
                if (elementType == typeof(int)) return FieldType.ListInt32;
                if (elementType == typeof(string)) return FieldType.ListString;

                if (elementType.IsDefined(typeof(SerializableAttribute), false) && HasBinaryField(elementType))
                    return FieldType.ListCustom;
            }

            throw new NotSupportedException($"不支持的类型：{type.Name}");
        }

        private static void SkipObject(BinaryReader reader)
        {
            FieldType fieldType = (FieldType)reader.ReadByte();
            switch (fieldType)
            {

                case FieldType.Int32: reader.ReadInt32(); break;
                case FieldType.Int64: reader.ReadInt64(); break;
                case FieldType.Float: reader.ReadSingle(); break;
                case FieldType.Double: reader.ReadDouble(); break;
                case FieldType.String: reader.ReadString(); break;
                case FieldType.Bool: reader.ReadBoolean(); break;

                case FieldType.ListInt32: SkipList(reader, FieldType.Int32); break;
                case FieldType.ListString: SkipList(reader, FieldType.String); break;

                case FieldType.ListCustom: SkipCustomList(reader); break;

                case FieldType.CustomClass: SkipCustomClassWithBase(reader); break;
            }
        }

        private static void SkipCustomClassWithBase(BinaryReader reader)
        {
            int fieldCount = reader.ReadInt32();
            for (int i = 0; i < fieldCount; i++)
            {
                ReadVarint(reader);
                SkipObject(reader);
            }
        }

        private static void SkipList(BinaryReader reader, FieldType elementType)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                reader.ReadByte();
                SkipFieldValue(reader, elementType);
            }
        }

        private static void SkipCustomList(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++) SkipObject(reader);
        }

        private static void SkipFieldValue(BinaryReader reader, FieldType fieldType)
        {
            switch (fieldType)
            {
                case FieldType.Int32: reader.ReadInt32(); break;
                case FieldType.Int64: reader.ReadInt64(); break;
                case FieldType.Float: reader.ReadSingle(); break;
                case FieldType.Double: reader.ReadDouble(); break;
                case FieldType.Bool: reader.ReadBoolean(); break;
                case FieldType.String: reader.ReadString(); break;

            }
        }

        private static void SerializeList<T>(BinaryWriter writer, List<T> list)
        {
            writer.Write(list.Count);
            foreach (var item in list) SerializeObject(writer, item);
        }

        private static List<T> DeserializeList<T>(BinaryReader reader)
        {
            List<T> list = new List<T>();
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++) list.Add((T)DeserializeObject(reader, typeof(T)));
            return list;
        }

        private static void SerializeCustomList(BinaryWriter writer, IList list)
        {
            writer.Write(list.Count);
            Type elementType = list.GetType().GetGenericArguments()[0];
            foreach (var item in list) SerializeObject(writer, item ?? Activator.CreateInstance(elementType));
        }

        private static IList DeserializeCustomList(BinaryReader reader, Type targetType)
        {
            Type elementType = targetType.GetGenericArguments()[0];
            IList list = (IList)Activator.CreateInstance(targetType);
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++) list.Add(DeserializeObject(reader, elementType));
            return list;
        }

        private static void WriteVarint(BinaryWriter writer, int value)
        {
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value > 0) b |= 0x80;
                writer.Write(b);
            } while (value > 0);
        }

        private static int ReadVarint(BinaryReader reader)
        {
            int value = 0;
            int shift = 0;
            byte b;
            do { b = reader.ReadByte(); value |= (b & 0x7F) << shift; shift += 7; }
            while ((b & 0x80) != 0);
            return value;
        }

        [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
        public class SerializerDataFieldAttribute : Attribute
        {
            public int FieldId { get; }
            public object DefaultValue { get; set; }

            public SerializerDataFieldAttribute(int fieldId)
            {
                FieldId = fieldId;
                DefaultValue = null;
            }
        }
    }
}
