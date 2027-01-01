// Copies the game's code under other names, so the Unity editor can use it next to its own: Patch.exe <Managed folder> <target folder>
// Only the copy in bin is changed. The parts that need Steam, a city or money are replaced by empty ones.
// With files after the folders it copies another mod instead, into a folder inside the one with the game's code, which it then uses.
using System;
using System.Collections.Generic;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Patch
{
    // Unity calls the scripts of every project Assembly-CSharp, and the test's own scripts need that name.
    static readonly Dictionary<string, string> Names = new Dictionary<string, string> { { "Assembly-CSharp", "CitiesGame" }, { "Assembly-CSharp-firstpass", "CitiesGame-firstpass" } };
    /// <summary>Windows the toolbar only opens and closes. Nothing in them runs.</summary>
    static readonly string[] Empty = { "PoliciesPanel", "EconomyPanel", "UnlockingPanel", "EconomyWrapper", "DefaultTool" };
    /// <summary>What a new road changes around it: the land, the squares for houses, trees and so on. There is none of it in the test.</summary>
    static readonly string[] Around = { "NetSegment.UpdateZones", "TerrainModify.UpdateArea", "RenderManager.UpdateInstance", "RenderManager.UpdateGroup", "RenderManager.UpdateGroups", "CoverageManager.CoverageUpdated", "NetTool.DispatchPlacementEffect",
        // The pictures of the info views, their windows and the names of districts. The switches for them are still the game's.
        "ElectricityManager.UpdateElectricityMapping", "WaterManager.UpdateWaterMapping", "WaterManager.AreaModified", "ImmaterialResourceManager.UpdateResourceMapping", "TransportManager.UpdateVisibility",
        "DisasterManager.UpdateHazardMapping", "BuildingManager.UpdateBuildingColors", "NetManager.UpdateSegmentColors", "NetManager.UpdateNodeColors", "InfoManager.ToggleModeUI",
        "DistrictManager.NamesModified", "DistrictManager.ParkNamesModified", "SteamHelper.UnlockAchievement" };
    /// <summary>The tools that are used on the map. They run before other scripts, and the test has a mouse of its own.</summary>
    static readonly string[] Tools = { "ToolBase", "ToolController", "NetTool" };

    static int Main(string[] a)
    {
        DefaultAssemblyResolver found = new DefaultAssemblyResolver();
        found.AddSearchDirectory(a[0]);
        if (a.Length > 2) found.AddSearchDirectory(Path.Combine(a[1], ".."));
        for (int i = 2; i < a.Length; i++) found.AddSearchDirectory(Path.GetDirectoryName(a[i]));
        for (int i = 2; i < a.Length; i++)
        {
            AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(a[i], new ReaderParameters { AssemblyResolver = found });
            Rename(mod.MainModule);
            foreach (TypeDefinition t in mod.MainModule.GetTypes()) foreach (MethodDefinition m in t.Methods) if (m.HasBody) GiveEvents(m.Body, mod.MainModule);
            mod.Write(Path.Combine(a[1], Path.GetFileName(a[i])));
        }
        if (a.Length > 2) return 0;
        // Only the game's own program can answer these. Nothing here talks to Steam.
        AssemblyDefinition shared = AssemblyDefinition.ReadAssembly(Path.Combine(a[0], "ColossalManaged.dll"), new ReaderParameters { AssemblyResolver = found });
        foreach (TypeDefinition t in shared.MainModule.GetTypes())
            if (t.Namespace == "ColossalFramework.PlatformServices") foreach (MethodDefinition m in t.Methods) if (m.IsInternalCall) { m.IsInternalCall = false; m.IsIL = m.IsManaged = true; Body(m, null); }
        shared.Write(Path.Combine(a[1], "ColossalManaged.dll"));
        foreach (KeyValuePair<string, string> name in Names)
        {
            AssemblyDefinition d = AssemblyDefinition.ReadAssembly(Path.Combine(a[0], name.Key + ".dll"), new ReaderParameters { AssemblyResolver = found });
            d.Name.Name = name.Value;
            d.MainModule.Name = name.Value + ".dll";
            Rename(d.MainModule);
            if (name.Key == "Assembly-CSharp") Change(d.MainModule);
            d.Write(Path.Combine(a[1], name.Value + ".dll"));
        }
        return 0;
    }

    /// <summary>The game's Unity always has a last event to ask for the keys in it. The editor's has none outside its own windows, so an empty one is made.</summary>
    static void GiveEvents(MethodBody body, ModuleDefinition m)
    {
        foreach (Instruction i in body.Instructions)
        {
            MethodReference called = i.Operand as MethodReference;
            if (called == null || called.Name != "get_current" || called.DeclaringType.FullName != "UnityEngine.Event") continue;
            i.OpCode = OpCodes.Newobj;
            i.Operand = new MethodReference(".ctor", m.TypeSystem.Void, called.DeclaringType) { HasThis = true };
        }
    }

    static void Rename(ModuleDefinition m) { foreach (AssemblyNameReference r in m.AssemblyReferences) if (Names.ContainsKey(r.Name)) r.Name = Names[r.Name]; }

    static void Change(ModuleDefinition game)
    {
        foreach (string type in Empty) foreach (MethodDefinition m in game.GetType(type).Methods) if (m.HasBody && !m.IsConstructor) Body(m, null);
        // Every expansion is there, and there is always enough money.
        Body(Method(game, "SteamHelper", "IsDLCOwned"), delegate(ILProcessor il) { il.Emit(OpCodes.Ldc_I4_1); });
        foreach (string name in new string[] { "PeekResource", "FetchResource" }) foreach (MethodDefinition m in game.GetType("EconomyManager").Methods) if (m.Name == name) Body(m, delegate(ILProcessor il) { il.Emit(OpCodes.Ldarg_2); });
        // No university gives a bonus.
        Body(Method(game, "UniqueFacultyAI", "IncreaseByBonus"), delegate(ILProcessor il) { il.Emit(OpCodes.Ldarg_1); });
        foreach (string name in Around)
        {
            string[] n = name.Split('.');
            foreach (MethodDefinition m in game.GetType(n[0]).Methods) if (m.Name == n[1]) Body(m, null);
        }
        Mouse(game);
    }

    /// <summary>The tools ask Unity for the mouse and the size of the screen. In the copy they ask the class BenchMouse, which the test fills in.</summary>
    static void Mouse(ModuleDefinition game)
    {
        TypeDefinition mouse = new TypeDefinition("", "BenchMouse", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, game.TypeSystem.Object);
        game.Types.Add(mouse);
        Dictionary<string, FieldDefinition> fields = new Dictionary<string, FieldDefinition>();
        AssemblyNameReference unity = null;
        foreach (AssemblyNameReference r in game.AssemblyReferences) if (r.Name == "UnityEngine") unity = r;
        MethodReference order = new MethodReference(".ctor", game.TypeSystem.Void, new TypeReference("UnityEngine", "DefaultExecutionOrder", game, unity)) { HasThis = true };
        order.Parameters.Add(new ParameterDefinition(game.TypeSystem.Int32));
        foreach (string name in Tools)
        {
            TypeDefinition type = game.GetType(name);
            if (name != "ToolBase")
            {
                CustomAttribute first = new CustomAttribute(order);
                first.ConstructorArguments.Add(new CustomAttributeArgument(game.TypeSystem.Int32, -200));
                type.CustomAttributes.Add(first);
            }
            foreach (MethodDefinition m in type.Methods)
            {
                if (!m.HasBody) continue;
                foreach (Instruction i in m.Body.Instructions)
                {
                    MethodReference called = i.Operand as MethodReference;
                    if (called == null) continue;
                    string field = null;
                    switch (called.DeclaringType.FullName + "." + called.Name)
                    {
                        // Unity hides a click from everybody while there is no window.
                        case "UnityEngine.Event.get_type": i.Operand = new MethodReference("get_rawType", called.ReturnType, called.DeclaringType) { HasThis = true }; continue;
                        case "UnityEngine.Input.get_mousePosition": field = "Position"; break;
                        case "UnityEngine.Screen.get_width": field = "Wide"; break;
                        case "UnityEngine.Screen.get_height": field = "Tall"; break;
                        case "UnityEngine.Cursor.get_visible": field = "Visible"; break;
                        default: continue;
                    }
                    if (!fields.ContainsKey(field)) mouse.Fields.Add(fields[field] = new FieldDefinition(field, FieldAttributes.Public | FieldAttributes.Static, called.ReturnType));
                    i.OpCode = OpCodes.Ldsfld;
                    i.Operand = fields[field];
                }
            }
        }
    }

    static MethodDefinition Method(ModuleDefinition game, string type, string name)
    {
        foreach (MethodDefinition m in game.GetType(type).Methods) if (m.Name == name) return m;
        throw new Exception(type + "." + name + " was not found.");
    }

    /// <summary>A new body that returns what is put on the stack, or nothing.</summary>
    static void Body(MethodDefinition m, Action<ILProcessor> value)
    {
        m.Body = new MethodBody(m);
        ILProcessor il = m.Body.GetILProcessor();
        if (value != null) value(il);
        else if (m.ReturnType.FullName != "System.Void")
        {
            m.Body.InitLocals = true;
            m.Body.Variables.Add(new VariableDefinition(m.ReturnType));
            il.Emit(OpCodes.Ldloc_0);
        }
        il.Emit(OpCodes.Ret);
    }
}
