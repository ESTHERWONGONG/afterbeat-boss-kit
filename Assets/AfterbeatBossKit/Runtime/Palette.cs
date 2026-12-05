using UnityEngine;

namespace Afterbeat.BossKit
{
    /// <summary>Single palette for the placeholder art. Replace models without changing gameplay roots.</summary>
    public static class Palette
    {
        public static readonly Color Floor = Hex("675044");
        public static readonly Color Wood = Hex("352D2A");
        public static readonly Color WoodLight = Hex("866747");
        public static readonly Color Wall = Hex("374B50");
        public static readonly Color Trim = Hex("253438");
        public static readonly Color Girl = Hex("B18259");
        public static readonly Color Skin = Hex("E5C2A0");
        public static readonly Color Hair = Hex("302622");
        public static readonly Color Cloth = Hex("B9A78B");
        public static readonly Color Sweeper = Hex("927789");
        public static readonly Color Shadow = Hex("111D29");
        public static readonly Color Paper = Hex("C7BA97");
        public static readonly Color Ink = Hex("423C34");
        public static readonly Color Accent = Hex("F7BA60");
        public static readonly Color Warning = Hex("F16F62");
        public static readonly Color Cool = Hex("77B2D5");
        public static readonly Color Success = Hex("93D7AB");
        public static readonly Color Text = Hex("F2DEC0");
        public static readonly Color AmbientSky = Hex("697E99");
        public static readonly Color AmbientEquator = Hex("58606B");
        public static readonly Color AmbientGround = Hex("302D32");
        public static readonly Color KeyLight = Hex("FFE8CA");

        public static Color Hex(string value)
        {
            Color result;
            ColorUtility.TryParseHtmlString("#" + value, out result);
            return result;
        }
    }

}
