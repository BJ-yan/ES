using UnityEngine;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// 方向 C × 明代丹青墨韵系统测试工作台色板、字号与动态 CJK 字体提供器。
    /// 视觉方向：深墨青半透明面板托底、宣纸米白正文、石绿/熟赭高亮与陈朱砂警示，确保 1080p PC 清晰可读。
    /// </summary>
    public static class WorkbenchTheme
    {
        public static readonly Color PanelBg = new Color(0.110f, 0.133f, 0.153f, 0.92f);         // 墨黛底板
        public static readonly Color PanelHeaderBg = new Color(0.153f, 0.184f, 0.208f, 0.96f);   // 顶栏/子标题栏
        public static readonly Color CardBg = new Color(0.173f, 0.204f, 0.227f, 0.92f);          // 卡片底色
        public static readonly Color CardSelectedBg = new Color(0.275f, 0.341f, 0.286f, 0.96f);  // 选中态青绿底
        public static readonly Color ButtonBg = new Color(0.224f, 0.263f, 0.294f, 1.0f);
        public static readonly Color ButtonPrimaryBg = new Color(0.357f, 0.482f, 0.416f, 1.0f);  // 石绿主操作
        public static readonly Color ButtonAccentBg = new Color(0.643f, 0.494f, 0.251f, 1.0f);   // 熟赭强调
        public static readonly Color ButtonDangerBg = new Color(0.600f, 0.247f, 0.196f, 1.0f);   // 陈朱砂警示
        public static readonly Color ButtonActiveBg = new Color(0.400f, 0.490f, 0.322f, 1.0f);   // 汁绿激活态
        public static readonly Color DividerColor = new Color(0.310f, 0.349f, 0.376f, 0.70f);

        public static readonly Color TextPrimary = new Color(0.937f, 0.910f, 0.847f, 1.0f);      // 宣纸米白
        public static readonly Color TextSecondary = new Color(0.733f, 0.706f, 0.643f, 1.0f);    // 淡墨灰
        public static readonly Color TextHighlight = new Color(0.875f, 0.745f, 0.467f, 1.0f);    // 熟赭金
        public static readonly Color TextWarning = new Color(0.941f, 0.478f, 0.392f, 1.0f);      // 朱砂预警
        public static readonly Color TextSuccess = new Color(0.576f, 0.796f, 0.624f, 1.0f);      // 嫩石绿

        public const int FontCaption = 12;
        public const int FontBody = 14;
        public const int FontLabel = 15;
        public const int FontHeading = 17;

        private static Font _cachedCjkFont;

        public static Font GetUiFont()
        {
            if (_cachedCjkFont != null)
            {
                return _cachedCjkFont;
            }

            try
            {
                string[] preferredOsFonts =
                {
                    "Hiragino Sans GB",
                    "PingFang SC",
                    "STHeiti",
                    "Microsoft YaHei",
                    "SimHei",
                    "Noto Sans CJK SC",
                    "Arial"
                };

                _cachedCjkFont = Font.CreateDynamicFontFromOSFont(preferredOsFonts, FontBody);
            }
            catch
            {
                _cachedCjkFont = null;
            }

            if (_cachedCjkFont == null)
            {
                _cachedCjkFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return _cachedCjkFont;
        }
    }
}
