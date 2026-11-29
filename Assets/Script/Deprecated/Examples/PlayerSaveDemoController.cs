using System;
using UnityEngine;

/// <summary>Retained for migration only. Use SaveService with an explicit slot index.</summary>
[Obsolete("Use SaveService.Save(slotIndex, data) and TryLoad(slotIndex, out data) instead.")]
public sealed class PlayerSaveDemoController : MonoBehaviour { }
