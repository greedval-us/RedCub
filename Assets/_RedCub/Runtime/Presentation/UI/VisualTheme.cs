using System;
using TMPro;
using UnityEngine;
namespace RedCub.Presentation
{
    [CreateAssetMenu(menuName="RedCub/Endless Visual Theme")]
    public sealed class VisualTheme:ScriptableObject
    {
        [Serializable] public struct NamedSprite{public string id;public Sprite sprite;}
        public TMP_FontAsset body,display;public NamedSprite[] sprites;
        public Sprite Get(string id){foreach(var item in sprites)if(item.id==id)return item.sprite;throw new InvalidOperationException("Missing sprite: "+id);}
        public Sprite Tile(int color)=>Get(color==0?"tile-blue":color==1?"tile-yellow":"tile-purple");
        public Color NumberInk(int color) => color == 1 ? new Color32(76, 48, 9, 255) : Color.white;
        public Color CueInk(int color) => color == 1 ? new Color32(120, 66, 8, 255) : Color.white;
        public Color Ink=>new Color32(13,49,92,255);
        public Color Muted=>new Color32(63,98,135,255);
    }
}
