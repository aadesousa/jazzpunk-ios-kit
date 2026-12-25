// Bridge to Plugins/iOS/JazzNative.mm. In the editor the pad comes from Unity's own joystick axes and vibration is only logged.
using System.Runtime.InteropServices;
using UnityEngine;

namespace JazzShim
{
    public static class JazzNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int JazzPad_Read(int slot, float[] six);
        [DllImport("__Internal")] static extern void JazzPad_Start();
        [DllImport("__Internal")] static extern void JazzHaptic_Set(float large, float small);
        [DllImport("__Internal")] static extern void JazzAudio_Playback();
        static readonly float[] f = new float[6];
        public static void Start() { JazzPad_Start(); JazzAudio_Playback(); }
        public static void AudioPlayback() { JazzAudio_Playback(); }
        public static void Haptic(float l, float s) { JazzHaptic_Set(l, s); }
        public static void ReadPads(PadState[] to)
        {
            for (int i = 0; i < to.Length; i++)
            {
                int b = JazzPad_Read(i, f); // -1 = nothing in this slot
                to[i] = b < 0 ? new PadState() : new PadState { connected = true, buttons = b, lx = f[0], ly = f[1], rx = f[2], ry = f[3], lt = f[4], rt = f[5] };
            }
        }
#else
        public static void Start() { }
        public static void AudioPlayback() { }
        public static void Haptic(float l, float s) { }
        public static void ReadPads(PadState[] to)
        {
            for (int i = 0; i < to.Length; i++) to[i] = new PadState();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (JazzTest.On) { to[0] = JazzTest.Pad; return; }
#endif
            string[] names = Input.GetJoystickNames();
            if (names.Length == 0 || string.IsNullOrEmpty(names[0])) return;
            var p = new PadState { connected = true };
            for (int b = 0; b < 10; b++) if (Input.GetKey(KeyCode.Joystick1Button0 + b)) p.buttons |= 1 << b;
            p.lx = Input.GetAxisRaw("Joy1 Axis 1"); p.ly = -Input.GetAxisRaw("Joy1 Axis 2"); p.rx = Input.GetAxisRaw("Joy1 Axis 4"); p.ry = -Input.GetAxisRaw("Joy1 Axis 5");
            p.lt = Input.GetAxisRaw("Joy1 Axis 9"); p.rt = Input.GetAxisRaw("Joy1 Axis 10");
            float x = Input.GetAxisRaw("Joy1 Axis 6"), y = Input.GetAxisRaw("Joy1 Axis 7");
            if (x > 0.5f) p.buttons |= PadState.Right; if (x < -0.5f) p.buttons |= PadState.Left; if (y > 0.5f) p.buttons |= PadState.Up; if (y < -0.5f) p.buttons |= PadState.Down;
            to[0] = p;
        }
#endif
    }
}
