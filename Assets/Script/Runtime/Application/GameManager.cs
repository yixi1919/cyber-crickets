using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class GameManager : MonoBehaviour
{




    public static GameManager Instance { get; private set; }
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        // Persistence is owned by GameBootstrap; this stays as a scene adapter.
    }

    [FormerlySerializedAs("aa")]
    [SerializeField] private AudioLibrary audioLibrary;

// Start is called before the first frame update
void Start()
    {
        if (GameBootstrap.Instance != null)
            GameBootstrap.Instance.Audio.Configure(audioLibrary);
    }

    // Update is called once per frame
    private void OnDestroy() { if (Instance == this) Instance = null; }
}

