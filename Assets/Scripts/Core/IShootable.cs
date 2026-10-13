using UnityEngine;

public interface IShootable
{
    /// <summary>
    /// Invoked when hit by a bullet.
    /// </summary>
    void OnShot(Vector2 hitDirection);
}
