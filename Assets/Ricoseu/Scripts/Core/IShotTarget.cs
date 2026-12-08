namespace Ricoseu
{
    /// <summary>Anything a ricochet trace stops at instead of bouncing off: drones, the player.</summary>
    public interface IShotTarget
    {
        void OnShot(ShotInfo info);
    }
}
