using System;
using System.Collections.Generic;
using UnityEngine;
using ValheimUI.Agent;
foreach (var (id, limit, final) in new (string, int, string)[] { ("revenge", 28, "esquecido"), ("fenrir", 21, "lobinha"), ("trial", 14, "unanimidade"), ("party", 36, "decepção"), ("watcher", 26, "você fez"), ("stranger", 22, "take this"), ("rabbits", 26, "casal"), ("deer", 12, "família"), ("seal", 8, "caminho"), ("chicks", 20, "compartilhada"), ("bear", 11, "urso"), ("inspection", 17, "alvará") })
{
    var log = new List<string>();
    using var scene = new EncounterScene(id, default, Vector3.forward, log.Add);
    var player = new ZDO();
    int i = 0;
    for (; i <= limit * 10; i++) if (scene.Render(i / 10f, player)) break;
    Console.WriteLine($"{id} {i / 10f}s {log.Count} {log[^1]}");
    if (i > limit * 10 || !log[^1].Contains(final)) throw new Exception(id);
}
public record struct ZDOID(int n);
public enum ZDOVars { s_chestItem, s_emote, s_emoteID, s_emoteOneshot, s_fuel, s_helmetItem, s_legItem, s_noBeard, s_noHair, s_rightItem, s_rightItemQuality, s_shoulderItem, s_tamed }
public class ZDO
{
    public ZDOID m_uid; public Vector3 p; public Vector3 GetPosition() => p; public void SetPosition(Vector3 v) => p = v; public Quaternion GetRotation() => default; public void SetRotation(Quaternion q) { }
    public void Set(object k, object v) { }
    public int GetInt(object k) => 0; public string GetString(object k) => "";
}
public static class Ext { public static int GetStableHashCode(this string x) => 0; }
public class ZSyncAnimation { public static int GetHash(string x) => 0; }
public class ZoneSystem { public static ZoneSystem instance = new(); public bool GetGroundHeight(Vector3 p, out float y) { y = 0; return true; } }
public class ZNetScene { public static ZNetScene instance = new(); public GameObject GetPrefab(string n) => new(); }
public class ZNetView : GameObject { }
public class ObjectDB { public static ObjectDB instance = new(); public GameObject GetItemPrefab(string n) => new(); }
public class ItemDrop : GameObject { public Item m_itemData = new(); public static void DropItem(Item i, int a, Vector3 p, Quaternion q) { } }
public class Item { public Item Clone() => new(); public GameObject m_dropPrefab; public Dictionary<string, string> m_customData = new(); public Item m_shared => this; public Item m_attack => this; public string m_attackAnimation = "swing"; public int m_attackRandomAnimations, m_attackChainLevels; }
public class ZRoutedRpc { public static ZRoutedRpc instance = new(); public static long Everybody = 1; public void InvokeRoutedRPC(params object[] args) { } }
public class FishRain { public const string Reward = "reward"; }
public class DalinhaWeather { public static GameObject Effect(params string[] a) => new(); }
public static class DalinhaStage
{
    static List<ZDO> all = new();
    public static ZDO Spawn(GameObject g, Vector3 p, Quaternion q, List<ZDOID> ids) { var z = new ZDO { p = p, m_uid = new(all.Count) }; ids.Add(z.m_uid); all.Add(z); return z; }
    public static ZDO Live(ZDOID id) => all[id.n]; public static void DressDancer(ZDO z) { }
    public static void Clear(List<ZDOID> ids) => ids.Clear();
}
namespace UnityEngine
{
    public class GameObject { public string name = "test"; public static implicit operator bool(GameObject x) => x != null; public T GetComponent<T>() where T : new() => new(); }
    public static class Mathf { public static float Min(float a, float b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b); public static float Clamp01(float a) => Math.Clamp(a, 0, 1); public static float Abs(float a) => Math.Abs(a); public static float Sqrt(float a) => MathF.Sqrt(a); }
    public record struct Quaternion(float a) { public static Quaternion identity => default; public static Quaternion LookRotation(Vector3 v) => default; public static Quaternion Euler(float x, float y, float z) => new(y); public static Quaternion operator *(Quaternion a, Quaternion b) => default; public static Vector3 operator *(Quaternion q, Vector3 p) => p; }
    public record struct Vector3(float x, float y, float z)
    {
        public float sqrMagnitude => x * x + y * y + z * z; public Vector3 normalized => this * (1 / MathF.Sqrt(sqrMagnitude)); public static Vector3 up => new(0, 1, 0); public static Vector3 forward => new(0, 0, 1);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => a + (-b); public static Vector3 operator -(Vector3 a) => a * (-1);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b); public static Vector3 operator *(float b, Vector3 a) => a * b;
        public static Vector3 Cross(Vector3 a, Vector3 b) => default; public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) => (b - a).sqrMagnitude <= d * d ? b : a + (b - a).normalized * d;
    }
}
