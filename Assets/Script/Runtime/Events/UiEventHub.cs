using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
public static class UiEventHub
{
    //public static EM I;

    /*    public Action InitializeUI;

        public void CallInitializeUI()
        {
            InitializeUI?.Invoke();
        }*/

    public static event Action CloseOtherUi;

    public static void RaiseCloseOtherUi()
    {
        CloseOtherUi?.Invoke();
    }




}
