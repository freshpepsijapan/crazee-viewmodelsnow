using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace Crazee.ViewmodelSnow
{
    internal sealed class Coating : IDisposable
    {
        private readonly Plugin plugin;
        private readonly Player player;
        internal readonly bool Local;
        internal int Generation;
        internal int VisibleCount;
        private readonly Dictionary<Renderer, SnowSurface> surfaces = new Dictionary<Renderer, SnowSurface>();
        private readonly List<Renderer> scratch = new List<Renderer>();
        private readonly List<BodyRenderer> body = new List<BodyRenderer>();
        private readonly List<Renderer> stale = new List<Renderer>();
        private Material snow;
        private int mainLevel;
        private float cap;
        private readonly CarriedSnow carried = new CarriedSnow();
        private CarriedSnow.Entry inHand;
        private GameObject held;
        private Vector3 neutralUp;
        private float drawUntil, nextDrawScan;

        private bool SyncHeld(float now)
        {
            var controller = player.HandsController;
            var current = controller != null && player.IsWeaponOrKnifeInHands ? controller.ControllerGameObject : null;
            var item = current ? carried.Touch(controller.Item, now) : null;
            if (ReferenceEquals(current, held) && item == inHand) return false;
            held = current;
            inHand = item;
            drawUntil = now + 1.2f;
            nextDrawScan = nextScan = 0f;
            stableAfter = now + 0.3f;
            return true;
        }
        private float coverage, nextScan, stableAfter, range;
        private int scan;
        private bool exposed;
        internal bool Clear { get { return coverage <= 0f; } }

        internal Coating(Plugin owner, Player target, bool local)
        {
            plugin = owner;
            player = target;
            Local = local;
            stableAfter = Time.time + 0.4f;
        }

        private void Register(Renderer source, CarriedSnow.Entry item = null, GameObject root = null, bool stowed = false)
        {
            if (!source || (!(source is MeshRenderer) && !(source is SkinnedMeshRenderer))) return;
            if (source.name == SnowSurface.Label) return;
            Mesh original = SnowSurface.SourceMesh(source);
            if (!original || original.vertexCount < 3 || original.vertexCount > 250000) return;
            SnowSurface existing;
            if (surfaces.TryGetValue(source, out existing))
            {
                if (existing.Original == original && existing.Item == item && existing.Root == root && existing.Stowed == stowed)
                {
                    existing.Generation = scan;
                    return;
                }
                existing.Dispose();
            }
            surfaces[source] = new SnowSurface(source, original, item != null) { Generation = scan, Item = item, Root = root, Stowed = stowed };
        }

        private void Scan()
        {
            ++scan;
            var model = player.PlayerBody;
            if (model && Local && plugin.Hands.Value)
            {
                EFT.Visual.LoddedSkin hands;
                if (model.BodySkins.TryGetValue(EBodyModelPart.Hands, out hands) && hands)
                    foreach (var r in hands.GetRenderers()) Register(r);
            }
            if (Local && plugin.Weapons.Value)
            {
                if (model)
                {
                    foreach (var view in model.SlotViews.GetValuesEnumerator())
                    {
                        var slot = view.EquipmentSlot;
                        if (slot != EquipmentSlot.FirstPrimaryWeapon && slot != EquipmentSlot.SecondPrimaryWeapon &&
                            slot != EquipmentSlot.Holster && slot != EquipmentSlot.Scabbard) continue;
                        var root = view.Model;
                        if (!root || root == held) continue;
                        var item = carried.Touch(view.ContainedItem.Value, Time.time);
                        if (item == null) continue;
                        scratch.Clear();
                        root.GetComponentsInChildren<Renderer>(true, scratch);
                        foreach (Renderer r in scratch) Register(r, item, root, true);
                    }
                }
                if (held && inHand != null)
                {
                    scratch.Clear();
                    held.GetComponentsInChildren<Renderer>(true, scratch);
                    foreach (Renderer r in scratch) Register(r, inHand, held);
                }
                scratch.Clear();
            }
            if (!Local && model)
            {
                foreach (var pair in model.BodySkins)
                    if (pair.Key != EBodyModelPart.Hands && pair.Value)
                        foreach (var r in pair.Value.GetRenderers()) Register(r);
                body.Clear();
                model.GetBodyRenderersNonAlloc(body);
                foreach (var group in body)
                    if (group.Renderers != null)
                        foreach (var r in group.Renderers) Register(r);
                body.Clear();
            }
            stale.Clear();
            foreach (var pair in surfaces) if (pair.Value.Generation != scan) stale.Add(pair.Key);
            foreach (Renderer r in stale)
            {
                surfaces[r].Dispose();
                surfaces.Remove(r);
            }
            stale.Clear();
        }

        internal void UpdateCoverage(bool falling, float distance, float dt, float now)
        {
            range = Local ? 1f : Mathf.Clamp01((plugin.Distance.Value - distance) / 5f);
            exposed = falling && Plugin.Exposed(player, Local);
            float build = plugin.BuildSeconds.Value, fade = plugin.FadeSeconds.Value;
            coverage = SnowMath.Step(coverage, exposed, dt, build, fade);
            if (Local)
            {
                bool changed = SyncHeld(now);
                carried.Update(player.Inventory, changed, now, exposed, dt, build, fade);
            }
            if (Clear || distance > plugin.Distance.Value + 10f)
            {
                if (surfaces.Count != 0) ReleaseSurfaces();
                if (Clear && carried.Count > 0) carried.Clear();
                return;
            }
            if (range <= 0f) return;
            cap = range * plugin.Intensity.Value * plugin.LightScale;
            mainLevel = SnowMath.Level(cap * coverage);
            if (cap > 0f) snow = plugin.FrostMaterial();
            if (now >= nextScan)
            {
                nextDrawScan = now + 0.06f;
                nextScan = now + (Local ? 0.55f : 1.8f);
                Scan();
            }
        }

        internal void Render(ref int budget)
        {
            VisibleCount = 0;
            if (Local && player && player.PlayerBody && !Clear && plugin.Weapons.Value)
            {
                float now = Time.time;
                bool changed = SyncHeld(now);
                if (changed || (held && now < drawUntil && now >= nextDrawScan && nextScan > now + 0.02f))
                {
                    Scan();
                    nextDrawScan = now + 0.06f;
                    nextScan = now + 0.55f;
                }
            }
            if (surfaces.Count == 0) return;
            bool enabled = player && player.PlayerBody && player.HealthController != null && player.HealthController.IsAlive &&
                !Clear && range > 0 && plugin.Intensity.Value > 0 &&
                (Local || plugin.Bots.Value);
            bool firstPerson = Local && enabled && player.PointOfView == EPointOfView.FirstPerson;
            Vector3 drawUp = Vector3.up;
            bool drawing = false;
            if (Local && enabled)
            {
                var gun = player.HandsController as Player.FirearmController;
                bool reloading = gun != null && gun.IsInReloadOperation();
                bool spawning = gun != null && gun.IsInSpawnOperation();
                if (player.IsInventoryOpened || player.IsSprintEnabled || spawning || reloading ||
                    (gun != null && gun.IsInInteraction()))
                    stableAfter = Time.time + 0.25f;
                if (gun != null && held && !reloading && !player.IsInventoryOpened)
                {
                    var links = gun.HandsHierarchy;
                    var bone = links && links.Transforms != null ?
                        links.GetTransformOutOfRangeSafe(ECharacterWeaponBones.weapon) : null;
                    if (bone && Time.time >= stableAfter && !spawning)
                        neutralUp = bone.InverseTransformDirection(Vector3.up);
                    if (bone && neutralUp.sqrMagnitude > 0.9f && (spawning || Time.time < drawUntil))
                    {
                        drawing = true;
                        drawUp = bone.TransformDirection(neutralUp);
                    }
                }
            }
            int brightness = plugin.Brightness.Value;
            bool canCapture = enabled && Time.time >= stableAfter;
            foreach (var entry in surfaces)
            {
                var surface = entry.Value;
                bool show = enabled && (!Local || (surface.Weapon ?
                    plugin.Weapons.Value && surface.Root && surface.Source &&
                    (surface.Stowed || (firstPerson && surface.Root == held && surface.Item == inHand)) &&
                    surface.Source.transform.IsChildOf(surface.Root.transform) : firstPerson && plugin.Hands.Value));
                int level = surface.Weapon ? SnowMath.Level(cap * surface.Item.Coverage) : mainLevel;
                if (show && level > 0 && !surface.Attempted && snow && (surface.Visible || (surface.Weapon && !surface.Stowed && surface.CanRestore)))
                {
                    bool restore = surface.CanRestore;
                    bool drawn = surface.Weapon && !surface.Stowed && drawing;
                    if (!restore && !drawn && (!canCapture && !surface.Stowed || budget <= 0)) continue;
                    if (!restore && !drawn) --budget;
                    try { surface.Build(snow, drawn ? drawUp : Vector3.up); }
                    catch (Exception ex) { plugin.Warn("Skipped mesh " + (surface.Original ? surface.Original.name : "(removed)"), ex); }
                }
                if (surface.Show(show, level, brightness)) ++VisibleCount;
            }
        }

        internal string Status()
        {
            int hands = 0, weapons = 0;
            foreach (var s in surfaces.Values) if (s.Weapon) ++weapons; else ++hands;
            return string.Format("exposed={0}, coverage={1:P0}, weapon={2:P0}, hand candidates={3}, weapon candidates={4}, visible={5}, carried weapons={6}",
                exposed, coverage, inHand == null ? 0f : inHand.Coverage, hands, weapons, VisibleCount, carried.Count);
        }

        private void ReleaseSurfaces()
        {
            foreach (var surface in surfaces.Values) surface.Dispose();
            surfaces.Clear();
            nextScan = 0f;
        }

        public void Dispose()
        {
            ReleaseSurfaces();
            carried.Clear();
            snow = null;
        }
    }
}
