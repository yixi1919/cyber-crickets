using System;
using UnityEngine;

namespace CyberCrickets.Battle
{
    // Both migrated game modes share GamePlay's camera and existing framework panels.
    [DefaultExecutionOrder(-100)]
    public sealed class BattleModeSelector : MonoBehaviour
    {
        [SerializeField] private GameObject arena, sandbox;
        [SerializeField] private bool useSandbox;
        public void Configure(GameObject fullArena, GameObject meleeSandbox) { arena = fullArena; sandbox = meleeSandbox; }
        private void Awake()
        {
            var debug = useSandbox || Array.IndexOf(Environment.GetCommandLineArgs(), "-sandbox") >= 0;
            arena.SetActive(!debug); sandbox.SetActive(debug);
        }
    }
}
