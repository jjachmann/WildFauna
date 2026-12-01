// Stand-ins for the few Valheim / BepInEx / WildFauna types the body code touches (preview only).
using System;
using UnityEngine;

public class LevelEffects : MonoBehaviour { public Renderer m_mainRender; public GameObject m_baseEnableObject; }
public class Character : MonoBehaviour { public Vector3 GetVelocity() => Vector3.zero; }

public static class Heightmap
{
    [Flags] public enum Biome { None = 0, Meadows = 1, Swamp = 2, Mountain = 4, BlackForest = 8, Plains = 16, AshLands = 32, DeepNorth = 64, Ocean = 256, Mistlands = 512 }
    [Flags] public enum BiomeArea { Edge = 1, Median = 2, Everything = 3 }
}

public static class Pathfinding { public enum AgentType { Humanoid, Wolf, Troll, GoblinBruteSize, HorseSize } }

namespace BepInEx.Configuration
{
    public class ConfigEntry<T> { public T Value; }
    public class ConfigDescription { public ConfigDescription(string d, object range = null) { } }
    public class AcceptableValueRange<T> { public AcceptableValueRange(T a, T b) { } }
    public class ConfigFile
    {
        public ConfigEntry<T> Bind<T>(string s, string k, T v, string d) => new ConfigEntry<T> { Value = v };
        public ConfigEntry<T> Bind<T>(string s, string k, T v, ConfigDescription d) => new ConfigEntry<T> { Value = v };
    }
}

namespace WildFauna
{
    internal class PreviewLog
    {
        public bool Quiet;
        public void LogInfo(object o) { if (!Quiet) Console.WriteLine("[info] " + o); }
        public void LogDebug(object o) { if (System.Environment.GetEnvironmentVariable("WF_DEBUG") == "1") Console.WriteLine("[dbg] " + o); }
        public void LogWarning(object o) => Console.WriteLine("[warn] " + o);
        public void LogError(object o) => Console.WriteLine("[ERROR] " + o);
    }

    internal static class WildFaunaPlugin { internal static readonly PreviewLog Log = new PreviewLog(); }

    internal static class Parts { internal static void Matte(Material m) { } }

    internal static class CoatPainter
    {
        internal static float Albedo = 0.6f;
        internal static Texture2D Finish(Color32[] px, int w, int h, string name, bool albedo = true)
        {
            if (albedo && Albedo != 1f)
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    px[i] = new Color32((byte)(c.r * Albedo), (byte)(c.g * Albedo), (byte)(c.b * Albedo), c.a);
                }
            var tex = new Texture2D(w, h) { name = name };
            tex.SetPixels32(px);
            return tex;
        }
    }
}
