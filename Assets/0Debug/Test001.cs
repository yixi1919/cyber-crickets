using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Test001 : MonoBehaviour
{


    GameBootstrap game;
    void Awake()
    {
        game = GameBootstrap.Instance;
    }
    

    void Start()
    {
        game.Settings.SetBgmVolume(0.9f);
    }

    void Update()
    {
        if (game.Input.Jump.WasPressedThisFrame())
        {
            game.Pause.SetPaused(this, true);

        }
    }
}
