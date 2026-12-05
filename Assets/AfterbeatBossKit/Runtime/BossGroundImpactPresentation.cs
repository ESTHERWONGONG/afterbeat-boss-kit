using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Afterbeat.BossKit
{
    /// <summary>
    /// Pooled presentation only. The controller owns landing, damage and CC knockback.
    /// Tick once from its clock; the existing camera rig consumes the two local offsets.
    /// No Update/LateUpdate, floor/collider edits, camera-transform writes or timeScale writes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossGroundImpactPresentation : MonoBehaviour
    {
        [Range(0, .045f)] public float cameraTranslation = .028f;
        [Range(0, 1.2f)] public float cameraDegrees = .58f;
        [Range(.1f, .6f)] public float shakeSeconds = .30f;
        [Range(0, 1)] public float blurIntensity = .32f;
        [Range(.004f, .05f)] public float blurClamp = .018f;
        [Range(.08f, .45f)] public float blurSeconds = .21f;
        [Min(.006f)] public float groundLift = .022f;
        [Header("Persistent build-referenced templates (runtime clones only)")]
        public Material waveMaterialTemplate, darkMaterialTemplate, stoneMaterialTemplate;
        public VolumeProfile volumeProfileTemplate;
        public Vector3 CameraLocalPositionOffset { get; private set; }
        public Vector3 CameraLocalEulerOffset { get; private set; }
        public float BlurPulseWeight { get; private set; }
        public bool BlurAvailable { get; private set; }
        public int TriggerCount { get; private set; }
        public int ActiveImpactCount { get; private set; }
        public int PoolCapacity => PoolSize;
        public int DebrisCapacity => PoolSize * DebrisCount;
        public float FeedbackAge => shakeAge;
        public event Action<Vector3, float> ImpactTriggered;

        const int PoolSize = 3, DebrisCount = 20, PlateCount = 8;
        const float EffectSeconds = 1.15f;
        sealed class Chip
        {
            public Transform transform;
            public Vector3 start, velocity, spin, euler;
            public float size, lifetime;
        }
        sealed class Slot
        {
            public GameObject root;
            public Transform wave, echo, cracks, stain;
            public MeshRenderer waveRenderer, echoRenderer, crackRenderer, stainRenderer;
            public readonly Transform[] plates = new Transform[PlateCount];
            public readonly Chip[] debris = new Chip[DebrisCount];
            public bool active;
            public float age, radius, strength, angle;
            public Vector3 point;
        }
        readonly Slot[] slots = new Slot[PoolSize];
        readonly List<Mesh> ownedMeshes = new List<Mesh>();
        readonly List<Material> ownedMaterials = new List<Material>();
        Material waveMaterial, darkMaterial, stoneMaterial;
        Mesh annulus, disc, stone, plate;
        MaterialPropertyBlock block;
        GameObject worldRoot, volumeObject;
        Volume volume;
        VolumeProfile profile;
        MotionBlur motionBlur;
        Transform observer;
        bool initialized;
        int nextSlot;
        float shakeAge = 100, shakeStrength, shakeSeed;

        void Awake() { Initialize(); }
        void Initialize()
        {
            if (initialized) return;
            block = new MaterialPropertyBlock();
            worldRoot = new GameObject("BossImpact_PooledWorldEffects");
            waveMaterialTemplate = NeedTemplate(waveMaterialTemplate, "Wave", "wave material");
            darkMaterialTemplate = NeedTemplate(darkMaterialTemplate, "Dark", "dark material");
            stoneMaterialTemplate = NeedTemplate(stoneMaterialTemplate, "Stone", "stone material");
            volumeProfileTemplate = NeedTemplate(volumeProfileTemplate, "ImpactVolume", "MotionBlur profile");
            waveMaterial = MakeMaterial("BossImpact_MutedAmber", waveMaterialTemplate, Palette.Accent);
            darkMaterial = MakeMaterial("BossImpact_FloorCracks", darkMaterialTemplate, Palette.Shadow);
            stoneMaterial = MakeMaterial("BossImpact_Stone", stoneMaterialTemplate, Color.Lerp(Palette.Wall, Palette.Floor, .35f));
            annulus = Own(BuildAnnulus()); disc = Own(BuildDisc()); stone = Own(BuildStone()); plate = Own(BuildPlate());
            for (int i = 0; i < PoolSize; i++) slots[i] = BuildSlot(i);
            initialized = true;
            ResetPresentation();
        }

        /// <summary>
        /// Local runtime Volume follows this camera's existing Volume trigger (or the camera).
        /// Does not change post-processing flags, the volume mask or the authored GlobalLook.
        /// Bind the player/ground anchor as observer for distance falloff, not the rear lens.
        /// </summary>
        public void BindCamera(Camera camera, Transform feedbackObserver = null)
        {
            Initialize(); observer = feedbackObserver;
            BlurAvailable = false; if (volume != null) volume.weight = 0;
            if (camera == null || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
            int mask = data.volumeLayerMask.value;
            if (!data.renderPostProcessing || mask == 0) return;
            if (volumeObject == null)
            {
                volumeObject = new GameObject("BossImpact_LocalBlur", typeof(SphereCollider), typeof(Volume));
                var sphere = volumeObject.GetComponent<SphereCollider>(); sphere.isTrigger = true; sphere.radius = .2f;
                volume = volumeObject.GetComponent<Volume>(); volume.isGlobal = false;
                volume.priority = 1001; volume.blendDistance = 0; volume.weight = 0;
                volume.sharedProfile = volumeProfileTemplate;
                // Volume.profile deep-clones the profile components; never mutate the asset.
                profile = volume.profile; profile.name = "BossImpact_RuntimeOnly";
                if (!profile.TryGet(out motionBlur)) throw new InvalidOperationException("Boss ImpactVolume template lacks MotionBlur.");
                motionBlur.active = true;
                motionBlur.mode.Override(MotionBlurMode.CameraOnly);
                motionBlur.quality.Override(MotionBlurQuality.Medium);
                motionBlur.intensity.Override(blurIntensity); motionBlur.clamp.Override(blurClamp);
            }
            int layer = 0; while (layer < 31 && (mask & (1 << layer)) == 0) layer++;
            volumeObject.layer = layer;
            var trigger = data.volumeTrigger != null ? data.volumeTrigger : camera.transform;
            volumeObject.transform.SetParent(trigger, false);
            volumeObject.transform.localPosition = Vector3.zero;
            volumeObject.transform.localRotation = Quaternion.identity;
            volumeObject.transform.localScale = Vector3.one;
            volume.enabled = true; BlurAvailable = true;
        }

        /// <param name="point">Actual ground hit point; never the boss's centre/hip position.</param>
        public void Trigger(Vector3 point, float radius = 2.5f, float strength = 1f, int seed = 0)
        {
            Initialize();
            if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z)) throw new ArgumentException("Finite landing point required.");
            radius = Mathf.Clamp(radius, .5f, 6f); strength = Mathf.Clamp(strength, .1f, 1.5f);
            var slot = slots[nextSlot]; nextSlot = (nextSlot + 1) % PoolSize;
            var rng = new System.Random(seed != 0 ? seed : unchecked(++TriggerCount * 7919));
            if (seed != 0) TriggerCount++;
            slot.point = point; slot.radius = radius; slot.strength = strength; slot.age = 0; slot.active = true;
            slot.angle = (float)rng.NextDouble() * 360;
            slot.root.transform.SetPositionAndRotation(point, Quaternion.Euler(0, slot.angle, 0));
            slot.root.transform.localScale = Vector3.one; slot.root.SetActive(true);
            for (int i = 0; i < DebrisCount; i++)
            {
                var c = slot.debris[i]; float angle = (float)rng.NextDouble() * Mathf.PI * 2;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                c.start = radial * Mathf.Lerp(.13f, radius * .3f, (float)rng.NextDouble()) + Vector3.up * .045f;
                c.velocity = radial * Mathf.Lerp(.5f, 1.6f, (float)rng.NextDouble()) + Vector3.up * Mathf.Lerp(1.3f, 2.7f, (float)rng.NextDouble());
                c.size = Mathf.Lerp(.035f, .085f, (float)rng.NextDouble());
                c.lifetime = Mathf.Lerp(.48f, .82f, (float)rng.NextDouble());
                c.spin = new Vector3(93 + i * 13, -150 + i * 17, 60 + i * 11);
                c.euler = new Vector3(i * 37, i * 71, i * 19);
            }
            float falloff = 1;
            if (observer != null)
            {
                var distance = observer.position - point; distance.y = 0;
                falloff = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(radius * .75f, radius * 2.5f, distance.magnitude));
            }
            shakeAge = 0; shakeStrength = Mathf.Clamp01(strength * falloff); shakeSeed = slot.angle * Mathf.Deg2Rad;
            ActiveImpactCount = 0; foreach (var item in slots) if (item.active) ActiveImpactCount++;
            UpdateSlot(slot); UpdateFeedback();
            ImpactTriggered?.Invoke(point, strength);
        }

        /// <summary>Manual gameplay tick; paused calls leave every mesh and feedback age frozen.</summary>
        public void Tick(float deltaTime, bool paused)
        {
            Initialize();
            if (paused || deltaTime <= 0) return;
            float dt = Mathf.Min(deltaTime, .1f); ActiveImpactCount = 0;
            foreach (var slot in slots)
            {
                if (!slot.active) continue;
                slot.age += dt;
                if (slot.age >= EffectSeconds) { slot.active = false; slot.root.SetActive(false); continue; }
                UpdateSlot(slot); ActiveImpactCount++;
            }
            shakeAge += dt; UpdateFeedback();
        }
        public void ResetPresentation()
        {
            CameraLocalPositionOffset = CameraLocalEulerOffset = Vector3.zero;
            shakeAge = 100; shakeStrength = BlurPulseWeight = 0; ActiveImpactCount = 0;
            if (volume != null) volume.weight = 0;
            foreach (var slot in slots) if (slot != null) { slot.active = false; if (slot.root != null) slot.root.SetActive(false); }
        }
        void UpdateFeedback()
        {
            float p = Mathf.Clamp01(shakeAge / Mathf.Max(.01f, shakeSeconds));
            float envelope = (1 - p) * (1 - p) * shakeStrength;
            float a = shakeAge * 76 + shakeSeed;
            CameraLocalPositionOffset = Vector3.ClampMagnitude(new Vector3(Mathf.Sin(a), Mathf.Sin(a * 1.21f + 1.4f), 0), 1) * (cameraTranslation * envelope);
            CameraLocalEulerOffset = new Vector3(Mathf.Sin(a * .83f + .6f), Mathf.Sin(a * 1.13f) * .45f, Mathf.Sin(a * .7f) * .3f) * (cameraDegrees * envelope);
            float blurPhase = Mathf.Clamp01(shakeAge / Mathf.Max(.01f, blurSeconds));
            BlurPulseWeight = Mathf.Sin(blurPhase * Mathf.PI) * (1 - blurPhase) * shakeStrength;
            if (volume != null)
            {
                motionBlur.intensity.value = Mathf.Clamp01(blurIntensity);
                motionBlur.clamp.value = Mathf.Clamp(blurClamp, 0, .2f);
                volume.weight = BlurAvailable ? Mathf.Clamp01(BlurPulseWeight) : 0;
            }
        }
        void UpdateSlot(Slot s)
        {
            float age = s.age, fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, EffectSeconds, age));
            float core = Mathf.Clamp(s.radius * .42f, .45f, 1.15f);
            float wavePhase = Mathf.Clamp01(age / .64f);
            float waveRadius = Mathf.Lerp(.18f, s.radius, 1 - Mathf.Pow(1 - wavePhase, 2));
            s.wave.localPosition = Vector3.up * groundLift;
            s.wave.localScale = new Vector3(waveRadius, 1, waveRadius);
            Tint(s.waveRenderer, Palette.Accent * 1.35f, .53f * (1 - wavePhase) * Mathf.Min(1, s.strength));
            float echoPhase = Mathf.Clamp01((age - .08f) / .72f);
            float echoRadius = Mathf.Lerp(.1f, s.radius * .78f, echoPhase);
            s.echo.localPosition = Vector3.up * (groundLift + .002f);
            s.echo.localScale = new Vector3(echoRadius, 1, echoRadius);
            Tint(s.echoRenderer, Palette.Accent * 1.07f, age < .08f ? 0 : .32f * (1 - echoPhase));
            s.cracks.localPosition = Vector3.up * (groundLift + .004f);
            s.cracks.localScale = new Vector3(s.radius * .64f, 1, s.radius * .64f);
            Tint(s.crackRenderer, Palette.Shadow, .8f * fade);
            s.stain.localPosition = Vector3.up * (groundLift - .004f);
            s.stain.localScale = new Vector3(core * .68f, 1, core * .68f);
            Tint(s.stainRenderer, Palette.Shadow, .28f * fade);
            for (int i = 0; i < PlateCount; i++)
            {
                float angle = i * 360f / PlateCount;
                float settle = Mathf.Exp(-age * 13) * Mathf.Sin(age * 25);
                s.plates[i].localScale = Vector3.one * core * Mathf.Clamp01(fade * 2);
                s.plates[i].localPosition = Vector3.up * (groundLift + Mathf.Max(-.006f, settle * .024f));
                s.plates[i].localRotation = Quaternion.Euler(settle * 4, angle, settle * (i % 2 == 0 ? 3 : -3));
            }
            foreach (var c in s.debris)
            {
                float t = Mathf.Clamp01(age / c.lifetime);
                c.transform.localPosition = c.start + c.velocity * age + Vector3.down * (4.9f * age * age);
                var pos = c.transform.localPosition; pos.y = Mathf.Max(.025f, pos.y); c.transform.localPosition = pos;
                c.transform.localRotation = Quaternion.Euler(c.euler + c.spin * age);
                c.transform.localScale = Vector3.one * c.size * Mathf.Pow(1 - t, .7f);
            }
        }

        Slot BuildSlot(int index)
        {
            var s = new Slot { root = new GameObject("BossImpact_Pool_" + index) };
            s.root.transform.SetParent(worldRoot.transform, false);
            s.waveRenderer = Part(s.root.transform, "HorizontalShockwave", annulus, waveMaterial, out s.wave);
            s.echoRenderer = Part(s.root.transform, "HorizontalEcho", annulus, waveMaterial, out s.echo);
            s.crackRenderer = Part(s.root.transform, "GroundCracks", Own(BuildCracks(index + 23)), darkMaterial, out s.cracks);
            s.stainRenderer = Part(s.root.transform, "CosmeticDepressionShade", disc, darkMaterial, out s.stain);
            for (int i = 0; i < PlateCount; i++) Part(s.root.transform, "CosmeticFloorPlate_" + i, plate, stoneMaterial, out s.plates[i]);
            for (int i = 0; i < DebrisCount; i++)
            {
                var c = new Chip(); Part(s.root.transform, "PooledStoneChip_" + i, stone, stoneMaterial, out c.transform); s.debris[i] = c;
            }
            s.root.SetActive(false); return s;
        }
        MeshRenderer Part(Transform parent, string name, Mesh mesh, Material material, out Transform part)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); part = go.transform; part.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }
        static T NeedTemplate<T>(T assigned, string resourceName, string description) where T : UnityEngine.Object
        {
            var value = assigned != null ? assigned : Resources.Load<T>("AfterbeatBossKit/BossImpact/" + resourceName);
            if (value == null) throw new InvalidOperationException("Missing persistent BossImpact " + description + "; run InstallBossImpactTemplates before creating this component.");
            return value;
        }
        Material MakeMaterial(string name, Material template, Color color)
        {
            if (template.shader == null) throw new InvalidOperationException("Boss impact template shader is missing.");
            var m = new Material(template) { name = name };
            m.SetColor("_BaseColor", color);
            ownedMaterials.Add(m); return m;
        }
        void Tint(Renderer renderer, Color rgb, float alpha)
        {
            rgb.a = Mathf.Clamp01(alpha); block.Clear(); block.SetColor("_BaseColor", rgb); renderer.SetPropertyBlock(block);
        }
        Mesh Own(Mesh m) { ownedMeshes.Add(m); return m; }
        static Mesh MakeMesh(string name, Vector3[] v, int[] triangles)
        {
            var m = new Mesh { name = name }; m.vertices = v; m.triangles = triangles; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        static Mesh BuildAnnulus()
        {
            const int n = 72; var v = new Vector3[n * 2]; var tri = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v[i * 2] = p * .99f; v[i * 2 + 1] = p * 1.01f;
                int j = (i + 1) % n; int t = i * 6; tri[t] = i * 2; tri[t + 1] = j * 2; tri[t + 2] = i * 2 + 1; tri[t + 3] = i * 2 + 1; tri[t + 4] = j * 2; tri[t + 5] = j * 2 + 1;
            }
            return MakeMesh("BossImpact_HorizontalAnnulus", v, tri);
        }
        static Mesh BuildDisc()
        {
            const int n = 40; var v = new Vector3[n + 1]; var t = new int[n * 3];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v[i + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % n; t[i * 3 + 2] = i + 1; }
            return MakeMesh("BossImpact_DepressionShade", v, t);
        }
        static Mesh BuildStone()
        {
            var v = new[] { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
            return MakeMesh("BossImpact_StoneChip", v, new[] { 0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1 });
        }
        static Mesh BuildPlate()
        {
            float a = 39 * Mathf.Deg2Rad; var v = new[] { new Vector3(.16f,0,0),new Vector3(.63f,0,0),new Vector3(Mathf.Cos(a)*.63f,0,Mathf.Sin(a)*.63f),new Vector3(Mathf.Cos(a)*.16f,0,Mathf.Sin(a)*.16f),new Vector3(.16f,-.014f,0),new Vector3(.63f,-.014f,0),new Vector3(Mathf.Cos(a)*.63f,-.014f,Mathf.Sin(a)*.63f),new Vector3(Mathf.Cos(a)*.16f,-.014f,Mathf.Sin(a)*.16f) };
            return MakeMesh("BossImpact_CosmeticPlate", v, new[] {0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7});
        }
        static Mesh BuildCracks(int seed)
        {
            var random = new System.Random(seed); var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 11; i++)
            {
                float angle = i * Mathf.PI * 2 / 11; var from = Vector3.zero;
                for (int j = 0; j < 4; j++)
                {
                    float distance = (j + 1) * Mathf.Lerp(.13f, .25f, (float)random.NextDouble());
                    float a = angle + Mathf.Lerp(-.16f, .16f, (float)random.NextDouble());
                    var to = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * distance;
                    Ribbon(from, to, .008f * (1 - j * .16f), v, t);
                    if (j == 2) Ribbon(to, to + Quaternion.Euler(0, 35, 0) * (to - from) * .5f, .004f, v, t);
                    from = to;
                }
            }
            return MakeMesh("BossImpact_GroundedCracks_" + seed, v.ToArray(), t.ToArray());
        }
        static void Ribbon(Vector3 a, Vector3 b, float width, List<Vector3> v, List<int> t)
        {
            var side = Vector3.Cross(Vector3.up, b - a).normalized * width; int k = v.Count;
            v.Add(a-side);v.Add(a+side);v.Add(b-side);v.Add(b+side);t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k+2);t.Add(k+1);t.Add(k+3);
        }
        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        void OnDisable() { ResetPresentation(); }
        void OnDestroy()
        {
            if (worldRoot != null) Destroy(worldRoot);
            if (volumeObject != null) Destroy(volumeObject);
            if (profile != null) Destroy(profile);
            foreach (var m in ownedMaterials) if (m != null) Destroy(m);
            foreach (var m in ownedMeshes) if (m != null) Destroy(m);
        }
    }
}
