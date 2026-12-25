// Stand-in for Unity 4's EllipsoidParticleEmitter + ParticleAnimator + ParticleRenderer (removed in 2018.3).
// The scene converter merges the three saved components into this one. The motion is simulated here, the way the old system
// did it, and a ParticleSystem that never simulates by itself only draws the result.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace JazzShim
{
    [Serializable] public struct LegacyParticle
    {
        public Vector3 position, velocity;
        public float size, energy, startEnergy, rotation, angularVelocity;
        public Color color;
        public Vector3 force;
    }

    // Everything that needs no scene object, so it can be tested outside Unity.
    [Serializable] public class LegacyParticleSettings
    {
        public float minSize = 0.1f, maxSize = 0.1f, minEnergy = 3f, maxEnergy = 3f, minEmission = 50f, maxEmission = 50f;
        public Vector3 worldVelocity, localVelocity, rndVelocity, tangentVelocity;
        public float emitterVelocityScale = 0.05f, angularVelocity, rndAngularVelocity;
        public bool rndRotation, worldSpace = true, oneShot;
        public Vector3 ellipsoid = Vector3.one;
        public float minEmitterRange;
        // ParticleAnimator
        public bool hasAnimator, animateColor;
        public Color c0 = Color.white, c1 = Color.white, c2 = Color.white, c3 = Color.white, c4 = Color.white;
        public Vector3 worldRotationAxis, localRotationAxis, rndForce, force;
        public float sizeGrow, damping = 1f;
        public bool autodestruct;

        public Color ColorAt(float age01)
        {
            float f = Mathf.Clamp01(age01) * 4f; int i = Mathf.Min(3, (int)f); f -= i;
            Color a = i == 0 ? c0 : i == 1 ? c1 : i == 2 ? c2 : c3, b = i == 0 ? c1 : i == 1 ? c2 : i == 2 ? c3 : c4;
            return new Color(a.r + (b.r - a.r) * f, a.g + (b.g - a.g) * f, a.b + (b.b - a.b) * f, a.a + (b.a - a.a) * f);
        }

        // Moves one particle by dt. Returns false when it has died.
        public bool Step(ref LegacyParticle p, float dt)
        {
            p.energy -= dt;
            if (p.energy <= 0f) return false;
            if (hasAnimator)
            {
                p.velocity += (force + p.force) * dt;
                if (damping != 1f) p.velocity *= Mathf.Pow(Mathf.Max(0f, damping), dt);
                if (sizeGrow != 0f) p.size *= Mathf.Pow(Mathf.Max(0f, 1f + sizeGrow), dt);
                if (animateColor) p.color = ColorAt(1f - p.energy / p.startEnergy);
            }
            p.position += p.velocity * dt;
            p.rotation += p.angularVelocity * dt;
            return true;
        }
    }
}
