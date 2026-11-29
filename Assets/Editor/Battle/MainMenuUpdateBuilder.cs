using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class MainMenuUpdateBuilder
{
    private static TMP_FontAsset Latin => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Plugins/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    private static TMP_FontAsset Chinese => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/NotoSansSC-Regular SDF 1.asset");
    private static Sprite Art(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/Sprite/CyberCrickets_v01/UI/UI_Components.png").OfType<Sprite>().First(s=>s.name==name);
    [MenuItem("Cyber Crickets/7 Update main menu panels")]
    public static void UpdateMenu()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var menu = Object.FindObjectOfType<MainMenuController>();
        // Legacy fields point to identically named inner images; UIService owns the UiPanel roots.
        var panels=menu.GetComponentsInChildren<UiPanel>(true);
        menu.LanguagePanel=panels.Single(p=>p.PanelId=="Language").gameObject;
        menu.CreditsPanel=panels.Single(p=>p.PanelId=="Credits").gameObject;
        menu.StartPanel=panels.Single(p=>p.PanelId=="Start").gameObject;
        menu.TutorialPanel=panels.Single(p=>p.PanelId=="Tutorial").gameObject;
        foreach(var panel in new[]{menu.StartPanel,menu.TutorialPanel}) {
            foreach(Transform child in panel.transform)child.gameObject.SetActive(true);
        }
        EditorUtility.SetDirty(menu);
        var start = menu.transform.Find("Buttons/start").GetComponent<Button>();
        UnityEventTools.RemovePersistentListener(start.onClick, 0); UnityEventTools.AddPersistentListener(start.onClick, menu.StartGame);
        menu.transform.Find("Buttons/credits").GetComponentInChildren<TMP_Text>().text="ABOUT";
        BuildLanguages(menu);
        BuildAbout(menu);
        var previous = menu.transform.Find("Version"); if(previous!=null)Object.DestroyImmediate(previous.gameObject);
        var version = Text(menu.transform,"Version","v"+PlayerSettings.bundleVersion,1280,825,250,32,18,Latin); version.alignment=TextAlignmentOptions.MidlineRight;
        version.gameObject.AddComponent<MenuVersionLabel>();
        // Keep version anchored to the viewport corner when the aspect ratio changes.
        var vr=(RectTransform)version.transform;vr.anchorMin=vr.anchorMax=vr.pivot=new Vector2(1,0);vr.anchoredPosition=new Vector2(-55,43);
        EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    }
    private static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
    {
        var o=new GameObject(name,typeof(RectTransform));o.transform.SetParent(parent,false);var r=(RectTransform)o.transform;
        r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
    }
    private static TMP_Text Text(Transform p,string name,string value,float x,float y,float w,float h,int size,TMP_FontAsset font=null)
    {
        var t=Node(p,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();t.font=font??Chinese??Latin;t.text=value;t.fontSize=size;t.color=new Color(.88f,.95f,.97f);t.raycastTarget=false;t.enableWordWrapping=true;t.overflowMode=TextOverflowModes.Truncate;return t;
    }
    private static void ResetPanel(GameObject panel,float w,float h)
    {
        for(var i=panel.transform.childCount-1;i>=0;i--)Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
        var r=(RectTransform)panel.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;
        var image=panel.GetComponent<Image>();if(image==null)image=panel.AddComponent<Image>();image.sprite=Art("Panel_Dialog");image.type=Image.Type.Sliced;image.color=Color.white;image.raycastTarget=true;panel.SetActive(false);
    }
    private static Button Button(Transform p,string name,string label,float x,float y,float w,float h)
    {
        var r=Node(p,name,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.sprite=Art("Button_Secondary");image.type=Image.Type.Sliced;
        var b=r.gameObject.AddComponent<UnityEngine.UI.Button>();b.targetGraphic=image;
        var colors=b.colors;colors.highlightedColor=new Color(.65f,1,1);colors.selectedColor=colors.highlightedColor;b.colors=colors;
        var text=Text(r,"Label",label,12,0,w-24,h,21);text.alignment=TextAlignmentOptions.Center;text.enableAutoSizing=true;text.fontSizeMin=17;text.fontSizeMax=21;
        return b;
    }
    private static void BuildLanguages(MainMenuController menu)
    {
        var p=menu.LanguagePanel;ResetPanel(p,1040,690);
        Text(p.transform,"Heading","LANGUAGE",45,30,950,55,34,Latin);
        Text(p.transform,"Hint","Choose a language. Your selection is saved automatically.",45,94,950,36,20,Latin);
        var buttons=new Button[LanguageCatalog.Options.Count];
        for(var i=0;i<buttons.Length;i++) {var o=LanguageCatalog.Options[i];buttons[i]=Button(p.transform,"Language_"+o.Code,o.Label,45+i%3*320,153+i/3*69,310,58);}
        var selected=Text(p.transform,"Selected language","",45,575,950,35,20);
        var picker=p.GetComponent<MenuLanguagePicker>();if(picker==null)picker=p.AddComponent<MenuLanguagePicker>();picker.Configure(buttons,selected);
        var close=Button(p.transform,"Back","BACK",680,617,310,48);UnityEventTools.AddPersistentListener(close.onClick,menu.CloseMenuPanels);
    }
    private static void BuildAbout(MainMenuController menu)
    {
        var p=menu.CreditsPanel;ResetPanel(p,1000,710);
        Text(p.transform,"Heading","项目简介",50,32,900,62,36);
        var body="《赛博斗蛐蛐》是一款以阵容搭配和兵种反制为核心的自动战斗游戏。二十种机械生物在六条战线上交战，地面与空中、轻甲与重甲、射程与支援技能共同决定战局。游戏没有预算限制，目标是理解敌阵，用更巧妙的组合尝试以弱胜强。\n\n怎么玩\n先观察右侧敌方阵容，再点击左侧兵种卡添加单位；减号、撤销和清空可调整队伍。选兵顺序决定前后排，先选的单位站在前面。准备好后点击“确认开战”，战斗会自动进行。\n\n战斗中可暂停、切换速度，点击单位查看生命和攻击目标。按 Esc 可打开框架暂停菜单。结算后可重试同一敌阵，或挑战下一支队伍。注意防空、破甲、范围伤害与治疗搭配，不断调整阵容，寻找有效反制。";
        var text=Text(p.transform,"Project introduction",body,50,118,900,460,25);text.lineSpacing=5;
        var back=Button(p.transform,"Back","BACK",640,630,310,48);UnityEventTools.AddPersistentListener(back.onClick,menu.CloseMenuPanels);
    }
}
