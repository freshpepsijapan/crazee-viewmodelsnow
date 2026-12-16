using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Weather;
using UnityEngine;

namespace Crazee.ViewmodelSnow
{
    [BepInPlugin("crazee-viewmodelsnow", "crazee-viewmodelsnow", "1.0.6")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal ConfigEntry<bool> Bots, Hands, Weapons, Diagnostics;
        internal ConfigEntry<float> Intensity, BuildSeconds, FadeSeconds, Distance;

        internal ConfigEntry<int> Brightness;
        private GameWorld world;
        private readonly Dictionary<Player, Coating> tracked = new Dictionary<Player, Coating>();
        private readonly List<Player> remove = new List<Player>();
        private readonly Frost frost = new Frost();
        private ConfigEntry<string> resolution;
        private Material shared;
        internal float LightScale = 1f;
        private Shader shader;
        private float tick, lastTick, nextLog, nextWarning, nextShader;
        private int generation;

        private void Awake()
        {
            Bots = Config.Bind("1. Surfaces", "AI", true, "Snow on living bots' clothing and worn gear.");
            Hands = Config.Bind("1. Surfaces", "First-person hands", true, "Snow on your first-person gloves and sleeves.");
            Weapons = Config.Bind("1. Surfaces", "Held weapons", true, "Snow builds up and fades on all carried weapons, including both long guns, your holster and backpack contents. Switching weapons preserves coverage.");
            Intensity = Slider("Maximum intensity", 0.75f, 0f, 1f, "Maximum opacity of the snow layer. Zero hides it.");
            Brightness = Config.Bind("2. Accumulation", "Snow brightness (%)", 50,
                new ConfigDescription("100% is the original brightness. Lower values darken the snow and higher values brighten it. Opacity stays the same.",
                    new AcceptableValueRange<int>(0, 200)));
            BuildSeconds = Slider("Buildup seconds", 60f, 0f, 300f, "Seconds of active snowfall outdoors to reach maximum intensity. Set to 0 for instant buildup.");
            FadeSeconds = Slider("Fade seconds", 45f, 0f, 300f, "Seconds to go from fully covered to clear when sheltered or snowfall stops. Set to 0 for instant clearing.");
            resolution = Config.Bind("3. Performance", "Snow texture resolution", "4K",
                new ConfigDescription("Switches live while snow is visible. No game restart or raid reload required. 4K uses 4096 x 4096 maps. 2K uses 2048 x 2048 with a quarter of the texture memory.",
                new AcceptableValueList<string>("4K", "2K")));
            Distance = Config.Bind("3. Performance", "AI distance", 65f, new ConfigDescription(
                "Maximum distance in metres to draw snow on AI.", new AcceptableValueRange<float>(10f, 150f)));
            Diagnostics = Config.Bind("4. Troubleshooting", "Log diagnostics", false,
                "Write snowfall, local cover, coverage and surface counts to BepInEx LogOutput.log every 10 seconds in a raid.");
            Logger.LogInfo("crazee-viewmodelsnow loaded. F12 settings are ready.");
        }

        private ConfigEntry<float> Slider(string key, float value, float min, float max, string hint)
        {
            return Config.Bind("2. Accumulation", key, value, new ConfigDescription(hint, new AcceptableValueRange<float>(min, max)));
        }

        internal void Warn(string message, Exception error)
        {
            if (Time.unscaledTime < nextWarning) return;
            nextWarning = Time.unscaledTime + 10f;
            Logger.LogWarning(message + " - " + error);
        }

        internal Material FrostMaterial()
        {
            int size = resolution.Value == "2K" ? 2048 : 4096;
            if (shared && frost.Size == size) return shared;
            if (Time.unscaledTime < nextShader) return shared;
            nextShader = Time.unscaledTime + 10f;
            if (!shader) shader = Shader.Find(Frost.ShaderName);
            if (!shader || !shader.isSupported)
            {
                Logger.LogWarning("Unlit frost shader unavailable. Retrying in ten seconds.");
                return null;
            }
            var mat = shared ? shared : new Material(shader) { name = "crazee-viewmodelsnow.Frost",
                hideFlags = HideFlags.HideAndDontSave, renderQueue = 2950 };
            try
            {
                string dir = System.IO.Path.GetDirectoryName(Info.Location);
                frost.Select(System.IO.Path.Combine(dir, Frost.FileName), size, mat);
                shared = mat;
                nextShader = 0;
                Logger.LogInfo("Snow layer shader is " + shader.name + ", Snow010A " + size + "x" + size);
            }
            catch (Exception ex)
            {
                if (!shared) Destroy(mat);
                Warn("Could not load Snow010A.bc3 beside crazee-viewmodelsnow.dll", ex);
            }
            return shared;
        }

        internal static bool Exposed(Player p, bool local)
        {
            var obstacle = WeatherObstacle.Instance;
            var roof = obstacle ? obstacle.MeshCollider : null;
            if (roof && roof.enabled && roof.gameObject.activeInHierarchy)
            {
                Vector3 point = p.Position + Vector3.up * 1.45f;
                var bones = p.PlayerBones;
                if (bones && bones.Head != null) point = bones.Head.position;
                RaycastHit hit;
                return !roof.Raycast(new Ray(point + Vector3.up * 100f, Vector3.down), out hit, 100f);
            }
            return p.Environment == EnvironmentType.Outdoor && (!local || !p.IsUnderRoof);
        }

        private void UpdateActor(Player player, bool local, bool falling, float dt, float now)
        {
            if (!player || !player.PlayerBody || !player.PlayerBones || player.HealthController == null ||
                !player.HealthController.IsAlive) return;
            if (local ? (!Hands.Value && !Weapons.Value) : (!Bots.Value || !player.IsAI)) return;
            Coating coat;
            if (!tracked.TryGetValue(player, out coat))
            {
                if (!falling) return;
                coat = new Coating(this, player, local);
                tracked.Add(player, coat);
            }
            coat.Generation = generation;
            try
            {
                float distance = local ? 0f : Vector3.Distance(player.Position, world.MainPlayer.Position);
                coat.UpdateCoverage(falling, distance, dt, now);
            }
            catch (Exception ex) { Warn("Surface scan skipped", ex); }
        }

        private void Poll(float now)
        {
            var weather = WeatherController.Instance;
            LightScale = weather ? SnowMath.Daylight(weather.SunHeight) : 1f;
            var controller = weather ? weather.RainController : null;
            var flakes = controller ? controller._snowFlakes : null;
            float amount = flakes ? flakes.Intensity : 0f;
            bool falling = SnowMath.Snowing(flakes && flakes.isActiveAndEnabled &&
                controller.State is RainController.AbstractStateWinter, amount);
            float dt = Mathf.Clamp(now - lastTick, 0f, 0.5f);
            lastTick = now;
            tick = now + 0.15f;
            ++generation;
            UpdateActor(world.MainPlayer, true, falling, dt, now);
            if (Bots.Value)
            {
                var players = world.AllAlivePlayersList;
                for (int i = 0; i < players.Count; ++i)
                    if (players[i] != world.MainPlayer) UpdateActor(players[i], false, falling, dt, now);
            }
            remove.Clear();
            foreach (var pair in tracked)
                if (pair.Value.Generation != generation || (!falling && pair.Value.Clear))
                    remove.Add(pair.Key);
            foreach (Player key in remove)
            {
                tracked[key].Dispose();
                tracked.Remove(key);
            }
            if (Diagnostics.Value && now >= nextLog)
            {
                nextLog = now + 10f;
                Coating local;
                string status = tracked.TryGetValue(world.MainPlayer, out local) ? local.Status() : "inactive";
                int visible = 0;
                foreach (var pair in tracked) if (!pair.Value.Local) visible += pair.Value.VisibleCount;
                Logger.LogInfo(string.Format("Snowing={0}, flakes={1:F3}, local={2}, visible AI surfaces={3}, daylight scale={4:P0}",
                    falling, amount, status, visible, LightScale));
            }
        }

        private void LateUpdate()
        {
            try
            {
                GameWorld current = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
                if (!current || current is HideoutGameWorld || !current.MainPlayer || !current.MainPlayer.PlayerBones)
                {
                    if (tracked.Count > 0 || !ReferenceEquals(world, null)) ResetRaid();
                    return;
                }
                if (current != world)
                {
                    ResetRaid();
                    world = current;
                    lastTick = Time.time;
                }
                if (Time.time >= tick) Poll(Time.time);
                if (tracked.Count == 0) return;
                int budget = 1;
                Coating local;
                if (tracked.TryGetValue(current.MainPlayer, out local)) local.Render(ref budget);
                foreach (var pair in tracked)
                    if (!pair.Value.Local) pair.Value.Render(ref budget);
            }
            catch (Exception ex)
            {
                Warn("Snow update skipped", ex);
                ResetRaid();
                tick = Time.time + 2f;
            }
        }

        private void ResetRaid()
        {
            foreach (var coat in tracked.Values) coat.Dispose();
            tracked.Clear();
            remove.Clear();
            world = null;
            tick = nextLog = nextShader = 0;
            shader = null;
            if (shared) Destroy(shared);
            shared = null;
            frost.Dispose();
        }

        private void OnDestroy() { ResetRaid(); }
    }
}
