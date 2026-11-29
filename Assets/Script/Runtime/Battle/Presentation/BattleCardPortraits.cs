using UnityEngine;
namespace CyberCrickets.Battle
{
    // UI-only transparent-padding bounds; original textures and combat sprites are unchanged.
    public static class BattleCardPortraits
    {
        public static Sprite Create(string id, Sprite source)
        {
            Rect uv;
            switch(id)
            {
                case "U01": uv = new Rect(0.0845295f, 0.1961722f, 0.8405104f, 0.5677831f); break;
                case "U02": uv = new Rect(0.0789474f, 0.2336523f, 0.9059011f, 0.4912281f); break;
                case "U03": uv = new Rect(0.1339713f, 0.3110048f, 0.7894737f, 0.3732057f); break;
                case "U04": uv = new Rect(0.0510367f, 0.2703349f, 0.9258373f, 0.4417863f); break;
                case "U05": uv = new Rect(0.0765550f, 0.0470494f, 0.9003190f, 0.8779904f); break;
                case "U06": uv = new Rect(0.0709729f, 0.1610845f, 0.8755981f, 0.6714514f); break;
                case "U07": uv = new Rect(0.0063796f, 0.1778309f, 0.9912281f, 0.6443381f); break;
                case "U08": uv = new Rect(0.1586922f, 0.1236045f, 0.6834131f, 0.7567783f); break;
                case "U09": uv = new Rect(0.0741627f, 0.3181818f, 0.9043062f, 0.3118022f); break;
                case "U10": uv = new Rect(0.1140351f, 0.2105263f, 0.8094099f, 0.5741627f); break;
                case "U11": uv = new Rect(0.2751196f, 0.1594896f, 0.5311005f, 0.6642743f); break;
                case "U12": uv = new Rect(0.1164274f, 0.1626794f, 0.7751196f, 0.6682616f); break;
                case "U13": uv = new Rect(0.0279107f, 0.2216906f, 0.9354067f, 0.4928230f); break;
                case "U14": uv = new Rect(0.0877193f, 0.2192982f, 0.8261563f, 0.6842105f); break;
                case "U15": uv = new Rect(0.2049442f, 0.1770335f, 0.6650718f, 0.6714514f); break;
                case "U16": uv = new Rect(0.0430622f, 0.1124402f, 0.9138756f, 0.8014354f); break;
                case "U17": uv = new Rect(0.0909091f, 0.0940989f, 0.8484848f, 0.8381180f); break;
                case "U18": uv = new Rect(0.0334928f, 0.2918660f, 0.9250399f, 0.3963317f); break;
                case "U19": uv = new Rect(0.0606061f, 0.2200957f, 0.8931419f, 0.5590112f); break;
                case "U20": uv = new Rect(0.0622010f, 0.1618820f, 0.9162679f, 0.6706539f); break;
                default: uv = new Rect(0,0,1,1); break;
            }
            var r=source.rect;
            return Sprite.Create(source.texture,new Rect(r.x+uv.x*r.width,r.y+uv.y*r.height,uv.width*r.width,uv.height*r.height),new Vector2(.5f,.5f),source.pixelsPerUnit);
        }
    }
}