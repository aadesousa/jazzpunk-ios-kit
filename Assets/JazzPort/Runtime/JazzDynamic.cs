// The game's car script reads and writes "particleSystem.enableEmission" by name while running. The old script language did that by generating
// code, which an iPhone does not allow, and Unity has dropped the shortcut properties. Plain reflection does the same job.
using System;
using System.Reflection;
using UnityEngine;

namespace JazzShim
{
    public static class JazzDynamic
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;
        public static object GetProperty(object target, string name)
        {
            if (target == null) throw new NullReferenceException(name);
            var go = target as GameObject; var c = target as Component; if (go == null && c != null) go = c.gameObject;
            if (go != null)
                switch (name)
                {
                    case "particleSystem": return go.GetComponent<ParticleSystem>();
                    case "light": return go.GetComponent<Light>();
                    case "audio": return go.GetComponent<AudioSource>();
                    case "renderer": return go.GetComponent<Renderer>();
                    case "transform": return go.transform;
                }
            var ps = target as ParticleSystem; if (ps != null && name == "enableEmission") return ps.emission.enabled;
            var p = target.GetType().GetProperty(name, All); if (p != null) return p.GetValue(target, null);
            var f = target.GetType().GetField(name, All); if (f != null) return f.GetValue(target);
            throw new MissingMemberException(target.GetType().FullName, name);
        }
        public static object SetProperty(object target, string name, object value)
        {
            var ps = target as ParticleSystem; if (ps != null && name == "enableEmission") { var e = ps.emission; e.enabled = Convert.ToBoolean(value); return value; }
            if (target == null) throw new NullReferenceException(name);
            var p = target.GetType().GetProperty(name, All); if (p != null) { p.SetValue(target, value is IConvertible && p.PropertyType.IsPrimitive ? Convert.ChangeType(value, p.PropertyType) : value, null); return value; }
            var f = target.GetType().GetField(name, All); if (f != null) { f.SetValue(target, value is IConvertible && f.FieldType.IsPrimitive ? Convert.ChangeType(value, f.FieldType) : value); return value; }
            throw new MissingMemberException(target.GetType().FullName, name);
        }
    }
}
