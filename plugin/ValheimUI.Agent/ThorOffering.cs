using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Kind = ItemDrop.ItemData.ItemType;

namespace ValheimUI.Agent
{
    // Observe the two vanilla broadcasts. The local operator may own the
    // machine, so neither the request nor the response necessarily reaches us.
    internal sealed class ThorOffering : IDisposable
    {
        private sealed class Pull
        {
            public float Start, End;
            public long Owner, Operator;
            public byte[] Input;
        }

        private static ThorOffering current;
        private readonly Dictionary<ZDOID, Pull> pending = new Dictionary<ZDOID, Pull>();
        private readonly Dictionary<ZDOID, long> requests = new Dictionary<ZDOID, long>();
        private static readonly int Start = "RPC_AnimateLever".GetStableHashCode();
        private static readonly int End = "RPC_AnimateLeverReturn".GetStableHashCode();
        private static readonly int Request = "RPC_RequestIncinerate".GetStableHashCode();
        private long world;

        [HarmonyPatch(typeof(ZRoutedRpc), "RPC_RoutedRPC")]
        private static class Observer
        {
            [HarmonyPrefix]
            private static void Prefix(ZRpc rpc, ZPackage pkg)
            {
                if (current == null || !ZNet.instance || !ZNet.instance.IsServer()) return;
                int pos = pkg.GetPos();
                try
                {
                    pkg.ReadLong();
                    long uid = pkg.ReadLong(), dest = pkg.ReadLong();
                    var id = pkg.ReadZDOID();
                    if (id == ZDOID.None) return;
                    int method = pkg.ReadInt();
                    if (method != Start && method != End && method != Request) return;
                    var peer = ZNet.instance.GetPeer(uid);
                    if (peer == null || peer.m_rpc != rpc || !peer.IsReady()) return;
                    current.Observe(id, uid, dest, method);
                }
                catch (Exception) { /* Ignore malformed or unsupported traffic. */ }
                finally { pkg.SetPos(pos); }
            }
        }

        private static bool Near(long uid, ZDO machine)
        {
            var peer = ZNet.instance.GetPeer(uid);
            if (peer == null || !peer.IsReady() || peer.m_characterID == ZDOID.None) return false;
            var player = ZDOMan.instance.GetZDO(peer.m_characterID);
            return player != null && !player.GetBool(ZDOVars.s_dead)
                && (player.GetPosition() - machine.GetPosition()).sqrMagnitude <= 64f;
        }

        private static Incinerator Device(ZDO z)
        {
            var prefab = ZNetScene.instance.GetPrefab(z.GetPrefab());
            return prefab ? prefab.GetComponent<Incinerator>() : null;
        }

        private void Observe(ZDOID id, long uid, long dest, int method)
        {
            var z = ZDOMan.instance.GetZDO(id);
            if (z == null || !Device(z)) return;
            if (method == Request)
            {
                if (dest == z.GetOwner() && Near(uid, z) && requests.Count < 64) requests[id] = uid;
                return;
            }
            if (dest != ZRoutedRpc.Everybody || z.GetOwner() != uid) return;
            float now = Time.realtimeSinceStartup;
            if (method == End)
            {
                if (pending.TryGetValue(id, out var pull) && pull.Owner == uid && pull.End == 0
                    && now - pull.Start >= 3f && now - pull.Start <= 12f) pull.End = now;
                return;
            }
            if (pending.ContainsKey(id) || pending.Count >= 64) return;
            if (!requests.TryGetValue(id, out var user)) user = uid;
            requests.Remove(id);
            var bytes = z.GetByteArray(ZDOVars.s_items);
            if (bytes == null || bytes.Length < 6 || bytes.Length > 65536 || !Near(user, z)) return;
            pending.Add(id, new Pull { Owner = uid, Operator = user, Input = (byte[])bytes.Clone(), Start = now });
        }

        public void Tick(float now, EncounterSettings settings, Action<long,FishRain> offer)
        {
            if (!ZNet.instance || !ZNet.instance.IsServer() || !ZNetScene.instance || !ObjectDB.instance)
            { Dispose(); return; }
            if (world != ZNet.instance.GetWorldUID()) { Dispose(); world = ZNet.instance.GetWorldUID(); }
            current = this;
            requests.Clear();
            if (pending.Count == 0) return;
            foreach (var pair in pending.ToArray())
            {
                var pull = pair.Value;
                var z = ZDOMan.instance.GetZDO(pair.Key);
                if (z == null || z.GetOwner() != pull.Owner || now - pull.Start > 16 ||
                    (pull.End > 0 && now - pull.End > 5))
                { pending.Remove(pair.Key); continue; }
                var after = z.GetByteArray(ZDOVars.s_items);
                if (after == null || after.SequenceEqual(pull.Input)) continue;
                // The machine broadcasts its return before conversion. A change
                // observed before that point could be a cancelled or edited load.
                if (pull.End == 0) { pending.Remove(pair.Key); continue; }
                // Consume before any external side effect; never retry a partial drop.
                pending.Remove(pair.Key);
                if (!Near(pull.Operator, z)) continue;
                try
                {
                    var device = Device(z);
                    if (!device || !device.m_defaultResult || device.m_defaultResult.name != "Coal") continue;
                    var input = Read(pull.Input);
                    var result = Read(after);
                    if (input.Count == 0 || input.Any(i => i.m_dropPrefab.name == "Coal" || i.m_shared.m_itemType == Kind.Fish || i.m_customData.ContainsKey(FishRain.Reward)) ||
                        result.Any(i => i.m_dropPrefab.name != "Coal")) continue;
                    int native = Yield(device, input);
                    if (result.Sum(i => i.m_stack) != native) continue;
                    int extra = 0;
                    var plan = new FishRain();
                    var regular = new List<ItemDrop.ItemData>();
                    foreach (var item in input)
                    {
                        int price = Special(item);
                        AddShare(plan, item, price);
                        int special = settings.Gear == 1 ? price : 0;
                        if (item.m_shared.m_itemType != Kind.Trophy)
                            special = special * (3 + item.m_quality) / 4;
                        if (special == 0) regular.Add(item);
                        else extra += special * item.m_stack;
                    }
                    int value = Math.Max(native, checked(Yield(device, regular) * settings.Coal + extra));
                    // A confirmed conversion can roll even when it yields no coal.
                    AgentPlugin.Log?.LogInfo($"Thor: points={plan.Points}, coal={value}, roll={settings.RainChance(plan.Points)}/10000");
                    offer(pull.Operator, plan);
                    if (value <= 0 || value > 5000) continue;
                    int bonus = value - native;
                    while (bonus > 0)
                    {
                        int stack = Math.Min(bonus, device.m_defaultResult.m_itemData.m_shared.m_maxStackSize);
                        if (stack < 1) break;
                        var coal = device.m_defaultResult.m_itemData.Clone();
                        coal.m_dropPrefab = device.m_defaultResult.gameObject;
                        ItemDrop.DropItem(coal, stack, z.GetPosition() + Vector3.up * 1.3f
                            + z.GetRotation() * Vector3.forward * 1.7f, Quaternion.identity);
                        bonus -= stack;
                    }

                }
                catch (FormatException e) { AgentPlugin.Log?.LogWarning("Thor: conversão ignorada. " + e.Message); }
                catch (Exception e) { AgentPlugin.Log?.LogWarning("Thor offering skipped: " + e.GetType().Name); }
            }
        }

        private static List<ItemDrop.ItemData> Read(byte[] bytes)
        {
            if (bytes.Length < 6 || bytes.Length > 65536) throw new FormatException("Tamanho de inventário inválido.");
            var pkg = new ZPackage(bytes);
            var version = (Version.Item)pkg.ReadInt();
            int count = pkg.ReadUShort();
            if ((int)version != 110 || count > 64) throw new FormatException("Versão ou contagem de itens incompatível.");
            var items = new List<ItemDrop.ItemData>();
            for (int i = 0; i < count; i++)
            {
                var loaded = ItemDrop.ItemData.Load(pkg, version);
                var item = loaded.itemData;
                if (!ObjectDB.instance.TryGetItemPrefab(loaded.prefabHash, out var prefab)) throw new FormatException("Item desconhecido no servidor.");
                item.m_dropPrefab = prefab;
                item.m_shared = prefab.GetComponent<ItemDrop>().m_itemData.m_shared;
                if (item.m_stack <= 0 || item.m_stack > item.m_shared.m_maxStackSize ||
                    item.m_quality < 1 || item.m_quality > item.m_shared.m_maxQuality || item.m_cheated)
                    throw new FormatException("Pilha, qualidade ou origem inválida.");
                items.Add(item);
            }
            if (pkg.GetPos() != pkg.Size()) throw new FormatException("Dados extras no inventário.");
            return items;
        }

        // Reproduce the game's recipe priority on detached clones only.
        private static int Yield(Incinerator device, List<ItemDrop.ItemData> items)
        {
            var shadow = new Inventory(true);
            foreach (var item in items) shadow.GetAllItems().Add(item.Clone());
            var converted = new List<ItemDrop>();
            foreach (var rule in device.m_conversions.OrderByDescending(c => c.m_priority))
                rule.AttemptCraft(shadow, converted);
            if (converted.Any(i => !i || i.name != "Coal")) throw new FormatException("Produto da conversão diferente de carvão.");
            return converted.Count + shadow.NrOfItemsIncludingStacks() / device.m_defaultCost;
        }

        private static string Region(string name)
        {
            switch (name)
            {
                case "TrophyEikthyr": case "TrophyDeer": case "TrophyBoar": case "TrophyNeck":
                case "Wood": case "Stone": case "LeatherScraps": case "DeerHide": case "Resin":
                case "Flint": case "FineWood": case "Honey": case "Raspberry": return "meadows";
                case "TrophyTheElder": case "TrophyFrostTroll": case "TrophyTroll": case "TrophySkeleton":
                case "TrophyGreydwarf": case "TrophyGreydwarfBrute": case "TrophyGreydwarfShaman":
                case "Bronze": case "Copper": case "Tin": case "CopperOre": case "TinOre":
                case "TrollHide": case "RoundLog": case "SurtlingCore": case "Blueberries":
                case "GreydwarfEye": case "Thistle": case "Carrot": return "forest";
                case "TrophyBonemass": case "TrophyAbomination": case "TrophyDraugr": case "TrophyLeech":
                case "TrophyWraith": case "TrophyBlob": case "Iron": case "IronScrap": case "Chain":
                case "Guck": case "ElderBark": case "Root": case "Ooze": case "Bloodbag":
                case "Entrails": case "Turnip": case "WitheredBone": return "swamp";
                case "TrophyDragonQueen": case "TrophyCultist": case "TrophyFenring": case "TrophyWolf":
                case "TrophySGolem": case "TrophyGolem": case "TrophyHatchling": case "WolfPelt":
                case "WolfFang": case "WolfClaw": case "WolfMeat": case "HairBundle": case "WolfHairBundle":
                case "DragonEgg": case "FreezeGland": case "Obsidian": case "Crystal":
                case "Silver": case "SilverOre": case "Onion": return "mountain";
                case "TrophyGoblinKing": case "TrophyGoblin": case "TrophyLox": case "TrophyDeathsquito":
                case "BlackMetal": case "BlackMetalScrap": case "LinenThread": case "Flax": case "Barley":
                case "BarleyFlour": case "Tar": case "Needle": case "LoxPelt": case "LoxMeat":
                case "GoblinTotem": case "Cloudberry": return "plains";
                case "TrophySeekerQueen": case "TrophyGjall": case "TrophySeekerBrute": case "TrophySeeker":
                case "TrophySeekerSoldier": case "TrophyHare": case "TrophyTick": case "Eitr": case "Sap":
                case "Carapace": case "ScaleHide": case "Softtissue": case "BlackMarble": case "Mandible":
                case "Bilebag": case "HareMeat": case "BugMeat": case "JuteBlue": case "YggdrasilWood":
                case "MushroomMagecap": case "MushroomJotunPuffs": case "RoyalJelly": case "Wisplight":
                case "MechanicalSpring": case "Wisp": case "DvergrNeedle": return "mistlands";
                case "TrophyFader": case "TrophyAsksvin": case "TrophyMorgen": case "TrophyVolture":
                case "FlametalNew": case "FlametalOreNew": case "AskHide": case "AskBladder":
                case "CharredBone": case "Blackwood": case "Grausten": case "Sulfur": case "ProustitePowder":
                case "GemstoneRed": case "GemstoneBlue": case "GemstoneGreen": return "ashlands";
                case "TrophySerpent": case "SerpentScale": case "SerpentMeat": case "Chitin": return "ocean";
                case "SealHide": case "SealBlubber": case "TrophySeal": case "TrophyMoose": return "deepnorth";
                default: return null;
            }
        }

        private static void AddShare(FishRain plan, ItemDrop.ItemData item, int price)
        {
            string n = item.m_dropPrefab.name;
            string biome = Region(n);
            bool trophy = item.m_shared.m_itemType == Kind.Trophy;
            int units = 1, grade = 1;
            if (trophy)
            {
                units = price == 50 ? 200 : price;
                if (price == 50) grade = 5;
            }
            else if (price > 0)
            {
                grade = Math.Min(4, item.m_quality);
                int tier = price;
                if (tier == 100) { biome = "ashlands"; units = 100; }
                else if (tier == 75) { biome = "mistlands"; units = 75; }
                else if (tier == 50) { biome = "plains"; units = 50; }
                else if (tier == 40) { biome = "mountain"; units = 40; }
                else if (tier == 25) { biome = "swamp"; units = 30; }
                else { biome = "forest"; units = 20; }
                units = FishRain.GearPoints(units, grade);
            }
            else if (biome == null)
            {
                var recipe = ObjectDB.instance.GetRecipe(item);
                if (recipe) biome = recipe.m_resources.Where(r => r.m_resItem)
                    .Select(r => Region(r.m_resItem.name)).FirstOrDefault(r => r != null && r != "meadows");
            }
            switch (n)
            {
                case "Bronze": case "Copper": case "Tin": case "Iron": case "Silver":
                case "BlackMetal": case "FlametalNew": case "LinenThread": case "BarleyFlour":
                case "Eitr": units = 3; break;
            }
            plan.Add(biome ?? "meadows", checked(units * item.m_stack), grade);
        }

        private static int Special(ItemDrop.ItemData item)
        {
            string n = item.m_dropPrefab.name;
            switch (item.m_shared.m_itemType)
            {
                case Kind.Trophy:
                    switch (n)
                    {
                        case "TrophyEikthyr": case "TrophyTheElder": case "TrophyBonemass":
                        case "TrophyDragonQueen": case "TrophyGoblinKing": case "TrophySeekerQueen":
                        case "TrophyFader": return 50;
                        case "TrophyFrostTroll": case "TrophyTroll": case "TrophySGolem": case "TrophyCultist": case "TrophyFenring":
                        case "TrophySerpent": case "TrophyGolem": case "TrophySeekerSoldier": case "TrophySeekerBrute":
                        case "TrophyGjall": case "TrophyAbomination": case "TrophyLox": return 15;
                        default: return 5;
                    }
                case Kind.OneHandedWeapon: case Kind.TwoHandedWeapon: case Kind.TwoHandedWeaponLeft:
                case Kind.Bow: case Kind.Shield: case Kind.Helmet: case Kind.Legs: case Kind.Chest:
                case Kind.Hands: case Kind.Shoulder: case Kind.Tool: case Kind.Utility: break;
                default: return 0;
            }
            var recipe = ObjectDB.instance.GetRecipe(item);
            if (!recipe) return 0;
            int tier = 0;
            foreach (var req in recipe.m_resources)
            {
                if (!req.m_resItem) continue;
                switch (req.m_resItem.name)
                {
                    case "Bronze": tier = Math.Max(tier, 15); break;
                    case "Iron": tier = Math.Max(tier, 25); break;
                    case "Silver": tier = Math.Max(tier, 40); break;
                    case "BlackMetal": tier = Math.Max(tier, 50); break;
                    case "Eitr": case "Carapace": case "ScaleHide": tier = Math.Max(tier, 75); break;
                    case "FlametalNew": case "AskHide": case "CharredBone": tier = 100; break;
                }
            }
            return tier;
        }

        public void Dispose()
        {
            if (current == this) current = null;
            pending.Clear();
            requests.Clear();
        }
    }
}
