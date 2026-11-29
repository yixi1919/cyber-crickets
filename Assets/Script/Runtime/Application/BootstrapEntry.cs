using System;
using System.Collections;
using UnityEngine;

/// <summary>The Bootstrap scene starts the existing services, then routes to the menu.</summary>
public sealed class BootstrapEntry : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return null;
        var args = Environment.GetCommandLineArgs();
        var experiment = Array.IndexOf(args, "-benchmark") >= 0 || Array.IndexOf(args, "-sandbox") >= 0;
        GameBootstrap.Instance.Scenes.Load(experiment ? "GamePlay" : "MainMenu");
    }
}
