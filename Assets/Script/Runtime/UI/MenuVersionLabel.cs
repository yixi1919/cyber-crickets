using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public sealed class MenuVersionLabel : MonoBehaviour
{
    private void Start() { GetComponent<TMP_Text>().text = "v" + Application.version; }
}
