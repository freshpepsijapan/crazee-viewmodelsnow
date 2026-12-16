using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using UnityEngine;

namespace Crazee.ViewmodelSnow
{
    internal sealed class CarriedSnow
    {
        internal sealed class Entry
        {
            internal float Coverage, LastSeen;
            internal readonly Dictionary<string, Layer> Layers = new Dictionary<string, Layer>();
            internal void Clear()
            {
                foreach (var layer in Layers.Values)
                    if (layer.Mesh) UnityEngine.Object.Destroy(layer.Mesh);
                Layers.Clear();
            }
        }

        internal sealed class Layer
        {
            internal Mesh Mesh;
            internal byte[] Mask;
            internal Color[] Colors;
        }

        internal void Clear()
        {
            foreach (var item in items.Values) item.Clear();
            items.Clear();
        }

        private readonly Dictionary<string, Entry> items = new Dictionary<string, Entry>();
        private readonly List<string> stale = new List<string>();
        private float refresh;
        internal int Count { get { return items.Count; } }

        internal Entry Touch(Item item, float now)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return null;
            Entry entry;
            if (!items.TryGetValue(item.Id, out entry))
                items.Add(item.Id, entry = new Entry());
            entry.LastSeen = now;
            return entry;
        }

        internal void Update(Inventory inventory, bool changed, float now, bool exposed,
                             float dt, float build, float fade)
        {
            if (inventory != null && (changed || now >= refresh))
            {
                refresh = now + 1f;
                foreach (var item in inventory.GetPlayerItems(EPlayerItems.Equipment))
                    if (item is Weapon || (item != null && item.GetItemComponent<KnifeComponent>() != null))
                        Touch(item, now);
                stale.Clear();
                foreach (var pair in items)
                    if (now - pair.Value.LastSeen > 2.5f) stale.Add(pair.Key);
                foreach (string key in stale) { items[key].Clear(); items.Remove(key); }
            }
            foreach (var item in items.Values)
            {
                item.Coverage = SnowMath.Step(item.Coverage, exposed, dt, build, fade);

            }
        }
    }
}
