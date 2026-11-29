using System;
using System.IO;
using UnityEngine;

public sealed class SaveService : MonoBehaviour
{
    private const int CurrentVersion = 1;
    private const int SlotCount = 3;
    private string SaveDirectory { get { return Path.Combine(Application.persistentDataPath, "saves"); } }

    public void Save(int slotIndex, PlayerSaveData data)
    {
        ValidateSlot(slotIndex);
        if (data == null) throw new ArgumentNullException(nameof(data));
        data.version = CurrentVersion;
        Directory.CreateDirectory(SaveDirectory);
        var savePath = GetSavePath(slotIndex);
        var temporaryPath = savePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonUtility.ToJson(data, true));
        if (File.Exists(savePath)) File.Delete(savePath);
        File.Move(temporaryPath, savePath);
    }

    public bool TryLoad(int slotIndex, out PlayerSaveData data)
    {
        ValidateSlot(slotIndex);
        data = null;
        var savePath = GetSavePath(slotIndex);
        if (!File.Exists(savePath)) return false;
        try
        {
            data = JsonUtility.FromJson<PlayerSaveData>(File.ReadAllText(savePath));
            return data != null && data.version > 0 && data.version <= CurrentVersion;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Save file ignored: {exception.Message}");
            data = null;
            return false;
        }
    }

    public bool HasSave(int slotIndex)
    {
        ValidateSlot(slotIndex);
        return File.Exists(GetSavePath(slotIndex));
    }

    public void Delete(int slotIndex)
    {
        ValidateSlot(slotIndex);
        var savePath = GetSavePath(slotIndex);
        if (File.Exists(savePath)) File.Delete(savePath);
    }

    private string GetSavePath(int slotIndex) { return Path.Combine(SaveDirectory, "slot-" + (slotIndex + 1) + ".json"); }
    private static void ValidateSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) throw new ArgumentOutOfRangeException("slotIndex", "Only slots 0, 1 and 2 are valid.");
    }
}

[Serializable]
public class PlayerSaveData
{
    public int version = 1;
    public int level;
    public int health;
    public Vector3 position;
    public bool hasDebugFlag;
}
