using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VAHealth;

namespace VAColdExposure
{
    [DefaultExecutionOrder(400), DisallowMultipleComponent]
    public sealed class ColdExposureFeedback : MonoBehaviour
    {
        private PlayerHealth player;
        private Transform armBone;
        private Quaternion restingRotation, shiveringRotation;
        private bool appliedShiver;
        private RawImage snowflake;
        private Texture2D snowflakeTexture;
        private Transform trail;
        private Vector3 trailCenter;
        private float visibilityDistance;
        private ParticleSystem snow;
        private AudioSource wind;
        private Material snowMaterial;
        private bool exposed;
        private const float WarningFadeSeconds = .22f;
        private float progress, targetWind, shiverStrength, warningFadeRemaining, warningFadeAlpha;

        public bool IsWarningVisible => exposed && snowflake != null && snowflake.isActiveAndEnabled;

        public void Initialize(PlayerHealth localPlayer, Transform trailFrame,
            Vector3 trailLocalCenter, Vector3 trailLocalSize)
        {
            Release();
            if (localPlayer == null || trailFrame == null) return;

            player = localPlayer;
            trail = trailFrame;
            trailCenter = trailLocalCenter;
            visibilityDistance = 32f + trail.TransformVector(Vector3.forward * trailLocalSize.z * .5f).magnitude;
            var held = player.GetComponent<VALockedCabin.HeldLanternView>();
            if (held != null) armBone = held.armsVisual;
            if (armBone == null)
            {
                var cam = player.GetComponentInChildren<Camera>();
                if (cam != null)
                    foreach (var bone in cam.GetComponentsInChildren<Transform>(true))
                        if (bone.name == "Bone_008") { armBone = bone; break; }
            }

            BindHealthBar();
            BuildSnow(trailLocalCenter, trailLocalSize);
            var sound = new GameObject("Wind across the survey trail");
            sound.transform.SetParent(transform, false);
            wind = sound.AddComponent<AudioSource>();
            wind.playOnAwake = false;
            wind.loop = true;
            wind.spatialBlend = 0f; // Distance to the trail and the shelter set audibility.
            wind.pitch = 1f;
            wind.volume = 0f;
            wind.clip = Resources.Load<AudioClip>("VAColdExposure/TrailWind");
        }

        public void SetConditions(bool exposed, float warningProgress, float approachWind)
        {
            bool entering = !this.exposed && exposed;
            if (this.exposed && !exposed && snowflake != null)
            {
                warningFadeRemaining = WarningFadeSeconds;
                warningFadeAlpha = snowflake.color.a;
            }
            this.exposed = exposed;
            progress = Mathf.Clamp01(warningProgress);
            targetWind = Mathf.Clamp01(approachWind);
            if (exposed && snowflake == null) BindHealthBar();
            if (exposed && snowflake != null && (entering || !snowflake.enabled))
            {
                snowflake.color = Color.white;
                snowflake.enabled = true;
            }
        }

        private void BindHealthBar()
        {
            if (player == null || snowflake != null) return;
            foreach (var hud in FindObjectsByType<HealthHUD>(FindObjectsInactive.Include))
            {
                if (hud.player != player) continue;
                var bar = hud.transform.Find("Health bar");
                if (bar == null) continue;
                var indicator = new GameObject("Cold exposure snowflake", typeof(RectTransform), typeof(RawImage));
                var rect = (RectTransform)indicator.transform;
                rect.SetParent(bar, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
                rect.pivot = new Vector2(0f, .5f);
                rect.anchoredPosition = new Vector2(6f, 0f);
                rect.sizeDelta = new Vector2(33f, 33f);
                snowflake = indicator.GetComponent<RawImage>();
                snowflake.raycastTarget = false;
                snowflakeTexture = MakeSnowflake();
                snowflake.texture = snowflakeTexture;
                snowflake.enabled = false;
                return;
            }
        }

        private static Texture2D MakeSnowflake()
        {
            // A dark one-pixel edge keeps the six branches legible over white snow.
            string[] rows = {
                "             ", "      #      ", "     ###     ", "  #   #   #  ",
                "  ##  #  ##  ", "   #######   ", "     ###     ",
                "   #######   ", "  ##  #  ##  ", "  #   #   #  ",
                "     ###     ", "      #      ", "             "
            };
            int side = rows.Length;
            var pixels = new Color32[side * side];
            for (int y = 1; y < side - 1; y++)
            for (int x = 1; x < side - 1; x++)
                if (rows[y][x] == '#')
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        pixels[(y + dy) * side + x + dx] = new Color32(20, 42, 69, 255);
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                if (rows[y][x] == '#') pixels[y * side + x] = new Color32(208, 243, 255, 255);
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false)
            {
                name = "Trail cold warning", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void BuildSnow(Vector3 center, Vector3 size)
        {
            var field = new GameObject("Blowing snow over the boot tracks");
            field.SetActive(false);
            field.transform.SetParent(trail, false);
            // Keep the flakes on the approach. The tent opens just beyond local Z = 0.
            float start = center.z - size.z * .5f;
            float end = Mathf.Min(-.65f, center.z + size.z * .5f);
            float length = Mathf.Max(.5f, end - start);
            field.transform.localPosition = new Vector3(center.x - size.x * .42f,
                Mathf.Clamp(center.y, .65f, 1.05f), start + length * .5f);
            snow = field.AddComponent<ParticleSystem>();
            var main = snow.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 4f;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.014f, .044f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.64f, .79f, .90f, .65f), new Color(.97f, .98f, 1f, .90f));
            main.maxParticles = 300;
            var shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x * .12f, 1.35f, length);
            var emission = snow.emission;
            emission.rateOverTime = 84f;
            var drift = snow.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.Local;
            drift.x = new ParticleSystem.MinMaxCurve(size.x * .23f, size.x * .3f);
            drift.y = new ParticleSystem.MinMaxCurve(-.16f, -.045f);
            drift.z = new ParticleSystem.MinMaxCurve(-.09f, .09f);
            var fade = snow.colorOverLifetime;
            fade.enabled = true;
            var color = new Gradient();
            color.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .18f),
                    new GradientAlphaKey(.9f, .76f), new GradientAlphaKey(0f, 1f) });
            fade.color = color;
            var renderer = field.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.2f;
            renderer.velocityScale = .021f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Sprites/Default is included by this project's Graphics Settings.
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                snowMaterial = new Material(shader) { name = "Icy spindrift" };
                renderer.sharedMaterial = snowMaterial;
            }
            field.SetActive(true);
        }

        private void LateUpdate()
        {
            if (player == null || trail == null) return;
            float step = Mathf.Min(Time.unscaledDeltaTime, .1f);
            float target = exposed ? Mathf.Lerp(.42f, 1f, progress) : 0f;
            shiverStrength = Mathf.MoveTowards(shiverStrength, target, step * 3f);
            UpdateArm();
            if (snowflake != null && exposed)
            {
                float pulse = .5f + .5f * Mathf.Sin(Time.time * 4f);
                snowflake.color = new Color(1f, 1f, 1f, .78f + .22f * Mathf.Lerp(1f, pulse, progress));
            }
            else if (snowflake != null && snowflake.enabled)
            {
                warningFadeRemaining = Mathf.Max(0f, warningFadeRemaining - step);
                snowflake.color = new Color(1f, 1f, 1f, warningFadeAlpha * warningFadeRemaining / WarningFadeSeconds);
                snowflake.enabled = warningFadeRemaining > 0f;
            }
            if (wind != null && wind.clip != null)
            {
                wind.volume = Mathf.MoveTowards(wind.volume, targetWind * .62f, step * .9f);
                if (wind.volume > .001f && !wind.isPlaying && !AudioListener.pause) wind.Play();
                if (wind.volume <= .001f && wind.isPlaying) wind.Stop();
            }
            if (snow != null)
            {
                bool nearby = (player.transform.position - trail.TransformPoint(trailCenter)).sqrMagnitude <
                    visibilityDistance * visibilityDistance;
                if (nearby && !snow.isPlaying) snow.Play();
                if (!nearby && snow.isPlaying) snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void UpdateArm()
        {
            if (armBone == null) return;
            RestoreArm();
            if (shiverStrength <= 0f) return;
            restingRotation = armBone.localRotation;
            float t = Time.time;
            float side = Mathf.Sin(t * 42f) + .4f * Mathf.Sin(t * 61f);
            var offset = Quaternion.Euler(Mathf.Sin(t * 53f) * .55f * shiverStrength,
                0f, side * .8f * shiverStrength);
            shiveringRotation = restingRotation * offset;
            armBone.localRotation = shiveringRotation;
            appliedShiver = true;
        }

        private void RestoreArm()
        {
            if (appliedShiver && armBone != null && Quaternion.Angle(armBone.localRotation, shiveringRotation) < .01f)
                armBone.localRotation = restingRotation;
            appliedShiver = false;
        }

        private void OnDisable()
        {
            RestoreArm();
            exposed = false;
            shiverStrength = targetWind = warningFadeRemaining = 0f;
            if (snowflake != null) snowflake.enabled = false;
            if (wind != null) { wind.Stop(); wind.volume = 0f; }
            if (snow != null) snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Release()
        {
            RestoreArm();
            if (snowflake != null) Destroy(snowflake.gameObject);
            if (snowflakeTexture != null) Destroy(snowflakeTexture);
            if (wind != null) Destroy(wind.gameObject);
            if (snow != null) Destroy(snow.gameObject);
            if (snowMaterial != null) Destroy(snowMaterial);
            snowflake = null;
            armBone = null;
            wind = null;
            snow = null;
            player = null;
            trail = null;
            exposed = false;
            progress = shiverStrength = targetWind = warningFadeRemaining = 0f;
        }

        private void OnDestroy() => Release();
    }
}
