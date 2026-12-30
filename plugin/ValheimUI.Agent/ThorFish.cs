using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValheimUI.Agent
{
    internal sealed class ThorFish : IDisposable
    {
        private static readonly System.Reflection.MethodInfo CopyShared =
            HarmonyLib.AccessTools.Method(typeof(object), "MemberwiseClone");
        private readonly List<ZDOID> spawned = new List<ZDOID>();
        private readonly Vector3 center;
        private readonly int count, seconds;
        private readonly Dictionary<string,GameObject> species;
        private readonly FishRain.Catch[] catches;
        private int next;
        private bool disposed;
        private readonly System.Random random = new System.Random();

        public ThorFish(Vector3 center, FishRain plan, int seconds)
        {
            this.center = center;
            count = plan.Count;
            catches = plan.Draw(random);
            this.seconds = Math.Max(1, seconds);
            species = ObjectDB.instance.m_items.Where(p => p && p.GetComponent<Fish>() &&
                p.GetComponent<ItemDrop>() && p.GetComponent<ZNetView>() &&
                p.GetComponent<ItemDrop>().m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Fish &&
                ZNetScene.instance.GetPrefab(p.name) == p).ToDictionary(p => p.name);
            if (catches.Any(c => !species.ContainsKey(c.Prefab))) throw new InvalidOperationException("No networked fish available");
        }

        public void Render(float elapsed)
        {
            if (disposed || elapsed < 0) return;
            if (elapsed >= seconds) { Dispose(); return; }
            // Leave time to land and pick up the last wave.
            float window = Math.Max(1, seconds - Math.Min(6, seconds / 3));
            int due = Math.Min(count, 1 + (int)(count * elapsed / window));
            for (; next < due; next++)
            {
                var choice = catches[next];
                var prefab = species[choice.Prefab];
                float angle = (float)(random.NextDouble() * 360);
                var at = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward *
                    (2f + 13f * (float)Math.Sqrt(random.NextDouble()));
                if (ZoneSystem.instance.GetGroundHeight(at, out float y)) at.y = Math.Max(at.y, y);
                at.y += 10f + (float)random.NextDouble() * 5f;
                var data = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
                data.m_dropPrefab = prefab;
                data.m_quality = Math.Min(choice.Quality, Math.Max(1, data.m_shared.m_maxQuality));
                data.m_customData[FishRain.Reward] = "fish";
                var drop = ItemDrop.DropItem(data, 1, at, Quaternion.Euler(0, angle, 0));
                var z = drop.GetComponent<ZNetView>().GetZDO();
                if (z == null) continue;
                spawned.Add(z.m_uid);
                z.Persistent = false;
                // A private shared-data copy avoids changing normal fish. Prevent
                // merging nearby drops into this temporary world object.
                drop.m_itemData.m_shared = (ItemDrop.ItemData.SharedData)CopyShared.Invoke(drop.m_itemData.m_shared, null);
                drop.m_itemData.m_shared.m_autoStack = false;
                drop.m_itemData.m_shared.m_maxStackSize = 1;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (ZDOMan.instance == null || !ZNetScene.instance) return;
            foreach (var id in spawned)
            {
                var z = ZDOMan.instance.GetZDO(id);
                if (z == null || !z.IsValid() || z.Persistent) continue;
                if (!species.Values.Any(p => p && ZNetScene.instance.GetPrefabHash(p) == z.GetPrefab())) continue;
                var item = new ItemDrop.ItemData();
                try { ItemDrop.LoadFromZDO(item, z); }
                catch (Exception) { continue; }
                if (item.m_pickedUp || item.m_stack != 1) continue;
                if (!z.IsOwner()) z.SetOwner(ZNet.GetUID());
                ZDOMan.instance.DestroyZDO(z);
            }
            spawned.Clear();
        }
    }
}
