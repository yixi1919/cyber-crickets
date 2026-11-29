using UnityEngine;
using UnityEngine.EventSystems;

namespace CyberCrickets.Battle
{
    public sealed class BattleCardPreview : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        private BattleArenaController owner;
        private string unitId;
        public void Configure(BattleArenaController arena, string id) { owner = arena; unitId = id; }
        public void OnPointerEnter(PointerEventData data) => owner.ShowUnitPreview(unitId);
        public void OnSelect(BaseEventData data) => owner.ShowUnitPreview(unitId);
    }
}
