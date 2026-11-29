using System;

/// <summary>Historic one-slot save data shape, retained only as migration documentation.</summary>
[Obsolete("Use PlayerSaveData with SaveService slots instead.")]
[Serializable]
public sealed class LegacyPlayerSaveData
{
    public int level;
    public int health;
    public float[] position;
}
