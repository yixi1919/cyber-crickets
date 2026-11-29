using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Canvas-free demonstration of the three JSON save slots.
/// Attach to the object whose position should be saved and restored.
/// </summary>
public sealed class ThreeSlotSaveDebugController : MonoBehaviour
{
    [SerializeField, Range(0, 2)] private int activeSlotIndex;
    [SerializeField] private bool hasDebugFlag;
    [SerializeField] private bool showOverlay = true;

    private const int OverlayWidth = 510;

    private void Start()
    {
        Debug.Log("[ThreeSlotSaveDebug] Ready. F1/F2/F3: select slot; F5: save; F9: load; F8: reset flag; F10: delete slot.");
        Debug.Log("[ThreeSlotSaveDebug] Save directory: " + System.IO.Path.Combine(Application.persistentDataPath, "saves"));
        LogSelectedSlot();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.f1Key.wasPressedThisFrame) SelectSlot(0);
        if (keyboard.f2Key.wasPressedThisFrame) SelectSlot(1);
        if (keyboard.f3Key.wasPressedThisFrame) SelectSlot(2);
        if (keyboard.f5Key.wasPressedThisFrame) SaveCurrentSlot();
        if (keyboard.f9Key.wasPressedThisFrame) LoadCurrentSlot();
        if (keyboard.f8Key.wasPressedThisFrame) ResetDebugFlag();
        if (keyboard.f10Key.wasPressedThisFrame) DeleteCurrentSlot();
    }

    private void SelectSlot(int slotIndex)
    {
        activeSlotIndex = slotIndex;
        LogSelectedSlot();
    }

    private void SaveCurrentSlot()
    {
        hasDebugFlag = true;
        var data = new PlayerSaveData
        {
            position = transform.position,
            hasDebugFlag = hasDebugFlag
        };
        GameBootstrap.Instance.Saves.Save(activeSlotIndex, data);
        Debug.Log("[ThreeSlotSaveDebug] Saved slot " + SlotNumber + ". Position=" + transform.position + ", flag=" + hasDebugFlag);
    }

    private void LoadCurrentSlot()
    {
        PlayerSaveData data;
        if (!GameBootstrap.Instance.Saves.TryLoad(activeSlotIndex, out data))
        {
            Debug.LogWarning("[ThreeSlotSaveDebug] Slot " + SlotNumber + " is empty. Save it first with F5.");
            return;
        }

        transform.position = data.position;
        hasDebugFlag = data.hasDebugFlag;
        Debug.Log("[ThreeSlotSaveDebug] Loaded slot " + SlotNumber + ". Position=" + transform.position + ", flag=" + hasDebugFlag);
    }

    private void ResetDebugFlag()
    {
        hasDebugFlag = false;
        Debug.Log("[ThreeSlotSaveDebug] Debug flag reset to false in memory. Press F5 to write this state to a slot.");
    }

    private void DeleteCurrentSlot()
    {
        GameBootstrap.Instance.Saves.Delete(activeSlotIndex);
        Debug.Log("[ThreeSlotSaveDebug] Deleted slot " + SlotNumber + ".");
    }

    private void LogSelectedSlot()
    {
        var exists = GameBootstrap.Instance != null && GameBootstrap.Instance.Saves.HasSave(activeSlotIndex);
        Debug.Log("[ThreeSlotSaveDebug] Selected slot " + SlotNumber + ". Contains save: " + exists);
    }

    private int SlotNumber { get { return activeSlotIndex + 1; } }

    private void OnGUI()
    {
        if (!showOverlay) return;
        var exists = GameBootstrap.Instance != null && GameBootstrap.Instance.Saves.HasSave(activeSlotIndex);
        GUI.Box(new Rect(12, 12, OverlayWidth, 142), "Three-slot JSON Save Debug");
        GUI.Label(new Rect(25, 42, 480, 22), "Current slot: " + SlotNumber + " | Exists: " + exists);
        GUI.Label(new Rect(25, 64, 480, 22), "Position: " + transform.position + " | Debug flag: " + hasDebugFlag);
        GUI.Label(new Rect(25, 90, 480, 22), "F1/F2/F3 Select   F5 Save   F9 Load");
        GUI.Label(new Rect(25, 112, 480, 22), "F8 Reset flag   F10 Delete selected slot");
    }
}
