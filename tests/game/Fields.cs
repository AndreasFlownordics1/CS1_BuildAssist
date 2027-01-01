// Writes the fields Unity stores for each script class, in file order: Fields.exe <Managed folder> <out file>
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

static class Fields
{
    static string folder;
    static Type unityObject;
    static readonly Dictionary<Type, bool> done = new Dictionary<Type, bool>();
    static readonly Queue<Type> todo = new Queue<Type>();
    static readonly StringBuilder o = new StringBuilder();

    static int Main(string[] a)
    {
        folder = a[0];
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
        {
            string p = Path.Combine(folder, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        unityObject = Assembly.LoadFrom(Path.Combine(folder, "UnityEngine.dll")).GetType("UnityEngine.Object");
        foreach (string f in new string[] { "ColossalManaged.dll", "Assembly-CSharp-firstpass.dll", "Assembly-CSharp.dll" })
        {
            Type[] types;
            try { types = Assembly.LoadFrom(Path.Combine(folder, f)).GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, delegate(Type t) { return t != null; }); Console.Error.WriteLine(f + ": " + e.LoaderExceptions[0].Message); }
            foreach (Type t in types) if (unityObject.IsAssignableFrom(t) && !t.IsGenericTypeDefinition) todo.Enqueue(t);
        }
        while (todo.Count > 0) Write(todo.Dequeue());
        File.WriteAllText(a[1], o.ToString());
        Console.WriteLine(done.Count + " classes");
        return 0;
    }

    static void Write(Type t)
    {
        if (done.ContainsKey(t)) return;
        done[t] = true;
        o.Append("C\t").Append(Name(t)).Append('\t').Append(t.Assembly.GetName().Name).Append('\n');
        List<Type> line = new List<Type>();
        for (Type b = t; b != null && b.Assembly != typeof(object).Assembly && b.Assembly != unityObject.Assembly; b = b.BaseType) line.Insert(0, b);
        foreach (Type b in line)
            foreach (FieldInfo f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (f.IsNotSerialized || f.IsInitOnly) continue;
                bool mark = false;
                foreach (CustomAttributeData d in CustomAttributeData.GetCustomAttributes(f)) mark |= d.Constructor.DeclaringType.Name == "SerializeField";
                if (!f.IsPublic && !mark) continue;
                string k = Kind(f.FieldType, 0);
                if (k == null) continue;
                o.Append("F\t").Append(f.Name).Append('\t').Append(k).Append('\n');
            }
    }

    static string Name(Type t) { return t.FullName; }

    static string Kind(Type t, int depth)
    {
        if (t.IsArray) { if (depth > 0 || t.GetArrayRank() != 1) return null; string k = Kind(t.GetElementType(), 1); return k == null ? null : "[]" + k; }
        if (t.IsGenericType) { if (depth > 0 || t.GetGenericTypeDefinition() != typeof(List<>)) return null; string k = Kind(t.GetGenericArguments()[0], 1); return k == null ? null : "[]" + k; }
        if (t.IsEnum) { string k = Kind(Enum.GetUnderlyingType(t), 0); return k + "|" + t.FullName; }
        if (t.IsPrimitive) return t.Name;
        if (t == typeof(string)) return "String";
        if (unityObject.IsAssignableFrom(t)) return "PPtr";
        if (t.Assembly == unityObject.Assembly) switch (t.Name) { case "Vector2": case "Vector3": case "Vector4": case "Quaternion": case "Color": case "Color32": case "Rect": case "RectOffset": case "LayerMask": case "AnimationCurve": case "Bounds": case "Matrix4x4": case "Gradient": return t.Name; default: return null; }
        if (t.Assembly == typeof(object).Assembly || t.IsInterface || t.IsAbstract || (!t.IsClass && !t.IsValueType)) return null;
        if ((t.Attributes & TypeAttributes.Serializable) == 0) return null;
        todo.Enqueue(t);
        return "{}" + Name(t);
    }
}
