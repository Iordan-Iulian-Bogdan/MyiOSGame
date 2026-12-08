namespace Ricoseu
{
    /// <summary>Phone vibration on impacts. No-op in the Editor.</summary>
    public static class Haptics
    {
        public static void Pulse()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            UnityEngine.Handheld.Vibrate();
#endif
        }
    }
}
