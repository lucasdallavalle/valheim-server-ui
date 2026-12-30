using System;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using ConditionalConfigSync;
using Sync = ConditionalConfigSync.ConditionalConfigSync;

[BepInPlugin(Id, "Mundo Craft Sync", "1.1.0")]
[BepInDependency("_shudnal.ConditionalConfigSync", "1.0.11")]
[BepInDependency(Craft, "4.0.7")]
public sealed class MundoCraftSync : BaseUnityPlugin
{
    const string Id = "local.mundo.craftsync";
    const string Craft = "aedenthorn.CraftFromContainers";
    ConfigFile file;
    ConfigEntry<float> range;
    Sync sync;
    DateTime last, pending;
    float next;
    int registered;

    void Register<T>(string section, string key)
    {
        var entry = (ConfigEntry<T>)file[new ConfigDefinition(section, key)];
        sync.AddConfigEntry(entry, ConfigSyncMode.AlwaysServerControlled);
        registered++;
    }

    void Awake()
    {
        file = Chainloader.PluginInfos[Craft].Instance.Config;
        range = (ConfigEntry<float>)file[new ConfigDefinition("General", "ContainerRange")];
        var required = Config.Bind("Server", "RequireClients", false,
            "Require Mundo Craft Sync on connecting clients. Read on startup.");
        sync = new Sync(Id) {
            DisplayName = "Mundo Craft Sync", CurrentVersion = "1.1.0",
            MinimumRequiredVersion = "1.1.0", ModRequired = required.Value,
            AllowClientConfigUpdatesWhenUnlocked = false
        };
        sync.IsLocked = true;
        Register<float>("General", "ContainerRange");
        foreach (var key in new [] { "Enabled", "LeaveOne", "PullByDistance" })
            Register<bool>("General", key);
        foreach (var key in new [] { "FuelDisallowTypes", "OreDisallowTypes" })
            Register<string>("General", key);
        foreach (var key in new [] { "EnablePullFuel", "EnablePullOre", "EnablePullCooking",
            "IgnoreShipContainers", "IgnoreWagonContainers", "IgnoreWoodChests", "IgnorePrivateChests",
            "IgnoreBlackMetalChests", "IgnoreReinforcedChests" })
            Register<bool>("Container Types", key);
        InstallBalance(); last = File.GetLastWriteTimeUtc(file.ConfigFilePath);
        sync.InitialSyncCompleted += Report;
        Report();
    }

    void Report()
    {
        Logger.LogInfo("Registered=" + registered + " range=" + range.Value +
            " required=" + sync.ModRequired + " locked=" + sync.IsLocked +
            " initialSync=" + sync.InitialSyncDone);
    }

    void Update()
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (now < next) return;
        next = now + 2f;
        if (registered != 15 || !ZNet.instance || !ZNet.instance.IsServer() || !ZNet.instance.IsDedicated()) return;
        try
        {
            var stamp = File.GetLastWriteTimeUtc(file.ConfigFilePath);
            if (stamp == last || !File.Exists(file.ConfigFilePath)) return;
            if (stamp != pending) { pending = stamp; return; }
            file.Reload();
            last = stamp;
            Report();
        }
        catch (Exception e)
        {
            next = now + 30f;
            Logger.LogWarning("Craft config reload failed: " + e.Message);
        }
    }
    static ConfigEntry<float> life, magic;
    static ConfigEntry<bool> vanilla;

    ConfigEntry<T> Rule<T>(string name, T value)
    {
        var entry = Config.Bind("Balance22", name, value, "Server-controlled combat setting");
        sync.AddConfigEntry(entry, ConfigSyncMode.AlwaysServerControlled);
        return entry;
    }

    void InstallBalance()
    {
        life = Rule("QueenKnifeHealthBonus", 0f);
        magic = Rule("QueenWeaponEitrBonus", 0f);
        vanilla = Rule("VanillaAdrenaline", false);
        new HarmonyLib.Harmony(Id).PatchAll(typeof(MundoCraftSync).Assembly);
        Logger.LogInfo("Balance22 health=" + life.Value + " eitr=" + magic.Value + " vanilla=" + vanilla.Value);
    }

    static string Equipped(Character character)
    {
        var p = character as Player;
        if (!p || p != Player.m_localPlayer) return null;
        var w = p.GetCurrentWeapon();
        return w != null && w.m_dropPrefab ? w.m_dropPrefab.name : null;
    }

    public static float Bonus(string name, bool health)
    {
        if (health) return name == "VAdagger_queen" ? life.Value : 0;
        switch (name) {
            case "VASwordQueen": case "VAQueen_greatsword": case "VAQueen_bow":
            case "VADual_VASwordQueen": return magic.Value;
            default: return 0;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SEMan), "ModifyHealthRegen")]
    class Health
    {
        static void Postfix(Character ___m_character, ref float __0)
        {
            if (life.Value > 0 && __0 > 0) __0 += Bonus(Equipped(___m_character), true);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SEMan), "ModifyEitrRegen")]
    class Magic
    {
        static void Postfix(Character ___m_character, ref float __0)
        {
            if (magic.Value > 0 && __0 > 0) __0 += Bonus(Equipped(___m_character), false);
        }
    }

    public static int Gain(string name, Skills.SkillType skill, bool heavy)
    {
        if (name.StartsWith("VA", StringComparison.Ordinal) || name.IndexOf("Blood",StringComparison.OrdinalIgnoreCase)>=0 ||
            name.IndexOf("Gold",StringComparison.OrdinalIgnoreCase)>=0 || name.IndexOf("FrostFire",StringComparison.OrdinalIgnoreCase)>=0 ||
            name.IndexOf("ThunderBlood",StringComparison.OrdinalIgnoreCase)>=0) return 0;
        switch(skill) {
            case Skills.SkillType.Knives: case Skills.SkillType.Unarmed: return 2;
            case Skills.SkillType.Spears: return 3;
            case Skills.SkillType.Axes: case Skills.SkillType.Swords: case Skills.SkillType.Clubs:
                if (name.IndexOf("Berserk",StringComparison.OrdinalIgnoreCase)>=0 || name.IndexOf("Dual",StringComparison.OrdinalIgnoreCase)>=0) return 2;
                return heavy ? 4 : 3;
            default: return 0;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Projectile), "Setup")]
    class Throw
    {
        static void Postfix(Projectile __instance, Character __0, ItemDrop.ItemData __4)
        {
            if (!vanilla.Value || !(__0 is Player) || __0 != Player.m_localPlayer || __4 == null ||
                !__4.m_dropPrefab || __4.m_shared.m_skillType != Skills.SkillType.Spears || __instance.m_adrenaline <= 0) return;
            if (Gain(__4.m_dropPrefab.name, Skills.SkillType.Spears, false) == 3) __instance.m_adrenaline = 5f;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Attack), "Start")]
    class Swing
    {
        static void Postfix(Attack __instance, Humanoid character, ItemDrop.ItemData weapon, bool __result)
        {
            if (!__result || !vanilla.Value || !(character is Player) || character != Player.m_localPlayer ||
                weapon == null || !weapon.m_dropPrefab || __instance.m_attackAdrenaline <= 0) return;
            var data = weapon.m_shared;
            if (data.m_itemType != ItemDrop.ItemData.ItemType.OneHandedWeapon &&
                data.m_itemType != ItemDrop.ItemData.ItemType.TwoHandedWeapon &&
                data.m_itemType != ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft) return;
            int gain = Gain(weapon.m_dropPrefab.name, data.m_skillType, data.m_itemType != ItemDrop.ItemData.ItemType.OneHandedWeapon);
            if (gain == 0) return;
            bool alt = data.m_secondaryAttack != null && __instance.m_attackAnimation == data.m_secondaryAttack.m_attackAnimation &&
                __instance.m_attackAnimation != data.m_attack.m_attackAnimation;
            __instance.m_attackAdrenaline = gain + (alt ? 2 : 0);
        }
    }
}
