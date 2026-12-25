// Stand-in for EllipsoidParticleEmitter + ParticleAnimator + ParticleRenderer, see LegacyParticleSettings.cs.
using System;
using UnityEngine;

namespace JazzShim
{
    public class ParticleEmitter : MonoBehaviour
    {
        public bool m_Emit = true;
        public LegacyParticleSettings s = new LegacyParticleSettings();
        // ParticleRenderer
        public bool rendererEnabled = true;
        public Material[] materials;
        public int stretchParticles;
        public float lengthScale = 2f, velocityScale, cameraVelocityScale, maxParticleSize = 0.25f;
        public int uvTileX = 1, uvTileY = 1;
        public float uvCycles = 1f;
        public int sortingOrder;

        const int Limit = 2000;
        LegacyParticle[] live = new LegacyParticle[16];
        ParticleSystem.Particle[] draw = new ParticleSystem.Particle[16];
        int count;
        float carry;
        bool hadParticles, shotFired;
        Vector3 lastPos;
        ParticleSystem ps;
        ParticleSystemRenderer pr;

        public bool emit { get { return m_Emit; } set { if (value && !m_Emit) shotFired = false; m_Emit = value; } }
        public float minSize { get { return s.minSize; } set { s.minSize = value; } }
        public float maxSize { get { return s.maxSize; } set { s.maxSize = value; } }
        public float minEnergy { get { return s.minEnergy; } set { s.minEnergy = value; } }
        public float maxEnergy { get { return s.maxEnergy; } set { s.maxEnergy = value; } }
        public float minEmission { get { return s.minEmission; } set { s.minEmission = value; } }
        public float maxEmission { get { return s.maxEmission; } set { s.maxEmission = value; } }
        public Vector3 worldVelocity { get { return s.worldVelocity; } set { s.worldVelocity = value; } }
        public Vector3 localVelocity { get { return s.localVelocity; } set { s.localVelocity = value; } }
        public int particleCount { get { return count; } }

        void Awake() { MakeRenderer(); lastPos = transform.position; }
        void OnEnable() { lastPos = transform.position; }

        void MakeRenderer()
        {
            GameObject host = gameObject;
            if (GetComponent<Renderer>() != null || GetComponent<ParticleSystem>() != null)
            {
                host = new GameObject("legacyParticles"); host.layer = gameObject.layer; host.transform.SetParent(transform, false);
            }
            ps = host.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.maxParticles = Limit; main.startSpeed = 0f;
            main.simulationSpace = s.worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            if (uvTileX * uvTileY > 1)
            {
                var ta = ps.textureSheetAnimation; ta.enabled = true; ta.numTilesX = uvTileX; ta.numTilesY = uvTileY; ta.cycleCount = Mathf.Max(1, Mathf.RoundToInt(uvCycles));
            }
            pr = host.GetComponent<ParticleSystemRenderer>();
            if (materials != null && materials.Length > 0) pr.sharedMaterial = materials[0];
            pr.maxParticleSize = maxParticleSize; pr.sortingOrder = sortingOrder; pr.enabled = rendererEnabled;
            pr.lengthScale = lengthScale; pr.velocityScale = velocityScale; pr.cameraVelocityScale = cameraVelocityScale;
            switch (stretchParticles)
            {
                case 3: pr.renderMode = ParticleSystemRenderMode.Stretch; break;
                case 4: pr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; break;
                case 5: pr.renderMode = ParticleSystemRenderMode.VerticalBillboard; break;
                default: pr.renderMode = ParticleSystemRenderMode.Billboard; if (stretchParticles == 2) pr.sortMode = ParticleSystemSortMode.Distance; break;
            }
        }

        public void ClearParticles() { count = 0; Push(); }
        public void Emit() { Emit(Mathf.RoundToInt(UnityEngine.Random.Range(s.minEmission, s.maxEmission))); }
        public void Emit(int n)
        {
            Vector3 ev = Vector3.zero;
            for (int i = 0; i < n; i++) Add(Spawn(ev));
            Push();
        }
        public void Emit(Vector3 pos, Vector3 velocity, float size, float energy, Color color)
        {
            Add(new LegacyParticle { position = pos, velocity = velocity, size = size, energy = energy, startEnergy = energy, color = color, force = RndForce() });
        }

        Vector3 RndForce() { return s.hasAnimator ? new Vector3(Rnd(s.rndForce.x), Rnd(s.rndForce.y), Rnd(s.rndForce.z)) : Vector3.zero; }
        static float Rnd(float half) { return half == 0f ? 0f : UnityEngine.Random.Range(-0.5f, 0.5f) * half; }

        LegacyParticle Spawn(Vector3 emitterVelocity)
        {
            Vector3 dir = UnityEngine.Random.onUnitSphere;
            Vector3 local = Vector3.Scale(dir * UnityEngine.Random.Range(s.minEmitterRange, 1f), s.ellipsoid);
            Vector3 v = s.localVelocity + new Vector3(Rnd(s.rndVelocity.x), Rnd(s.rndVelocity.y), Rnd(s.rndVelocity.z));
            if (s.tangentVelocity != Vector3.zero)
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized, up = Vector3.Cross(dir, side);
                v += side * s.tangentVelocity.x + up * s.tangentVelocity.y + dir * s.tangentVelocity.z;
            }
            var p = new LegacyParticle();
            if (s.worldSpace)
            {
                p.position = transform.TransformPoint(local);
                p.velocity = transform.TransformDirection(v) + s.worldVelocity + emitterVelocity * s.emitterVelocityScale;
            }
            else
            {
                p.position = local; p.velocity = v + transform.InverseTransformDirection(s.worldVelocity);
            }
            p.size = UnityEngine.Random.Range(s.minSize, s.maxSize);
            p.energy = p.startEnergy = Mathf.Max(0.001f, UnityEngine.Random.Range(s.minEnergy, s.maxEnergy));
            p.rotation = s.rndRotation ? UnityEngine.Random.Range(0f, 360f) : 0f;
            p.angularVelocity = s.angularVelocity + Rnd(s.rndAngularVelocity * 2f);
            p.color = s.hasAnimator && s.animateColor ? s.c0 : Color.white;
            p.force = RndForce();
            return p;
        }

        void Add(LegacyParticle p)
        {
            if (count >= Limit) return;
            if (count == live.Length) { Array.Resize(ref live, count * 2); Array.Resize(ref draw, count * 2); }
            live[count++] = p; hadParticles = true;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector3 pos = transform.position, ev = dt > 0f ? (pos - lastPos) / dt : Vector3.zero; lastPos = pos;
            if (dt > 0f)
            {
                for (int i = 0; i < count;)
                {
                    if (s.Step(ref live[i], dt)) i++; else live[i] = live[--count];
                }
                if (m_Emit) EmitFor(dt, ev);
            }
            Push();
            if (s.autodestruct && s.hasAnimator && hadParticles && count == 0 && (!m_Emit || s.oneShot)) Destroy(gameObject);
        }

        void EmitFor(float dt, Vector3 ev)
        {
            if (s.oneShot)
            {
                // everything at once, again when the last one has died
                if (count > 0 || (shotFired && s.autodestruct)) return;
                shotFired = true;
                int n = Mathf.RoundToInt(UnityEngine.Random.Range(s.minEmission, s.maxEmission));
                for (int i = 0; i < n; i++) Add(Spawn(ev));
                return;
            }
            carry += UnityEngine.Random.Range(s.minEmission, s.maxEmission) * dt;
            while (carry >= 1f) { carry -= 1f; Add(Spawn(ev)); }
        }

        void Push()
        {
            if (ps == null) return;
            for (int i = 0; i < count; i++)
            {
                var q = new ParticleSystem.Particle();
                q.position = live[i].position; q.velocity = live[i].velocity; q.startSize = live[i].size; q.startColor = live[i].color;
                q.rotation = live[i].rotation; q.startLifetime = live[i].startEnergy; q.remainingLifetime = live[i].energy;
                draw[i] = q;
            }
            ps.SetParticles(draw, count);
            if (!ps.isPaused) ps.Pause(false);
        }
    }
}
