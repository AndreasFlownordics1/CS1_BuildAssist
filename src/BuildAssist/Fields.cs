using System;
using System.Reflection;
using System.Reflection.Emit;

namespace CS1BuildAssist
{
    /// <summary>
    /// Reads, writes and calls what the game's tools keep to themselves. The small methods are made once when a city opens. After that they
    /// are as fast as the game's own code and leave no garbage behind in every frame.
    /// </summary>
    public static class Fields
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static Func<T, V> Reader<T, V>(string name)
        {
            FieldInfo f = Find<T, V>(name);
            DynamicMethod m = new DynamicMethod("Read_" + name, typeof(V), new Type[] { typeof(T) }, typeof(T), true);
            ILGenerator il = m.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, f);
            il.Emit(OpCodes.Ret);
            return (Func<T, V>)m.CreateDelegate(typeof(Func<T, V>));
        }

        public static Action<T, V> Writer<T, V>(string name)
        {
            FieldInfo f = Find<T, V>(name);
            DynamicMethod m = new DynamicMethod("Write_" + name, typeof(void), new Type[] { typeof(T), typeof(V) }, typeof(T), true);
            ILGenerator il = m.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Stfld, f);
            il.Emit(OpCodes.Ret);
            return (Action<T, V>)m.CreateDelegate(typeof(Action<T, V>));
        }

        /// <summary>A method that the game's tools keep to themselves, for one of them.</summary>
        public static D Method<D>(object tool, Type owner, string name) where D : class
        {
            MethodInfo m = owner.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (m == null) throw new MissingMethodException("The game's " + owner.Name + " no longer has " + name + ".");
            return Delegate.CreateDelegate(typeof(D), tool, m) as D;
        }

        private static FieldInfo Find<T, V>(string name)
        {
            FieldInfo f = typeof(T).GetField(name, Any);
            if (f == null || f.FieldType != typeof(V)) throw new MissingFieldException("The game's " + typeof(T).Name + " no longer has " + name + ".");
            return f;
        }
    }
}
