using System;
using UnityEngine;
using UnityEngine.UI;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// uGUI 控件构造辅助类（严守 ugui-skill.md 与 ugui-scrollview-setup.md：
    /// 全部使用显式 UnityEngine.UI 类型、RectMask2D + ContentSizeFitter 仅放 ScrollView Content、文本关闭 raycastTarget）。
    /// </summary>
    public static class WorkbenchUiBuilder
    {
        public static GameObject CreatePanel(
            Transform parent,
            string name,
            Color backgroundColor,
            bool raycastTarget = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = backgroundColor;
            img.raycastTarget = raycastTarget;
            return go;
        }

        public static UnityEngine.UI.Text CreateText(
            Transform parent,
            string name,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<UnityEngine.UI.Text>();
            text.font = WorkbenchTheme.GetUiFont();
            text.text = content ?? string.Empty;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static UnityEngine.UI.Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color backgroundColor,
            Action onClick,
            float preferredHeight = 30f,
            float preferredWidth = -1f,
            int fontSize = WorkbenchTheme.FontBody)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = backgroundColor;
            img.raycastTarget = true;

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            colors.fadeDuration = 0.12f;
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;
            if (preferredWidth > 0f)
            {
                le.minWidth = preferredWidth;
                le.preferredWidth = preferredWidth;
            }
            else
            {
                le.flexibleWidth = 1f;
            }

            var labelText = CreateText(go.transform, "Label", label, fontSize, WorkbenchTheme.TextPrimary, TextAnchor.MiddleCenter);
            StretchFill(labelText.rectTransform, 6f, 2f, 6f, 2f);
            return btn;
        }

        public static UnityEngine.UI.Toggle CreateCheckbox(
            Transform parent,
            string name,
            string label,
            bool initialValue,
            Action<bool> onChanged,
            float preferredWidth = 96f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Toggle), typeof(UnityEngine.UI.LayoutElement), typeof(UnityEngine.UI.HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);

            var hlg = go.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = 28f;
            le.preferredHeight = 28f;
            le.minWidth = preferredWidth;
            le.preferredWidth = preferredWidth;

            var boxGo = CreatePanel(go.transform, "Box", WorkbenchTheme.CardBg, raycastTarget: true);
            var boxLe = boxGo.AddComponent<UnityEngine.UI.LayoutElement>();
            boxLe.minWidth = 18f;
            boxLe.preferredWidth = 18f;
            boxLe.minHeight = 18f;
            boxLe.preferredHeight = 18f;

            var checkGo = CreatePanel(boxGo.transform, "Checkmark", WorkbenchTheme.ButtonPrimaryBg, raycastTarget: false);
            StretchFill(checkGo.GetComponent<RectTransform>(), 3f, 3f, 3f, 3f);

            var toggle = go.GetComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = boxGo.GetComponent<UnityEngine.UI.Image>();
            toggle.graphic = checkGo.GetComponent<UnityEngine.UI.Image>();
            toggle.isOn = initialValue;
            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(v => onChanged(v));
            }

            var txt = CreateText(go.transform, "Label", label, WorkbenchTheme.FontCaption, WorkbenchTheme.TextPrimary, TextAnchor.MiddleLeft);
            var txtLe = txt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            txtLe.flexibleWidth = 1f;
            txtLe.minWidth = Mathf.Max(36f, preferredWidth - 24f);

            return toggle;
        }

        public static UnityEngine.UI.Slider CreateSlider(
            Transform parent,
            string name,
            float minValue,
            float maxValue,
            float initialValue,
            bool wholeNumbers,
            Action<float> onValueChanged,
            float preferredHeight = 22f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = 1f;

            var bg = CreatePanel(go.transform, "Background", new Color(0.22f, 0.25f, 0.28f, 1f), raycastTarget: true);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.35f);
            bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.35f);
            faRt.anchorMax = new Vector2(1f, 0.65f);
            faRt.offsetMin = new Vector2(4f, 0f);
            faRt.offsetMax = new Vector2(-4f, 0f);

            var fill = CreatePanel(fillArea.transform, "Fill", WorkbenchTheme.ButtonPrimaryBg, raycastTarget: false);
            StretchFill(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            StretchFill(handleArea.GetComponent<RectTransform>(), 8f, 0f, 8f, 0f);

            var handle = CreatePanel(handleArea.transform, "Handle", WorkbenchTheme.TextHighlight, raycastTarget: true);
            var handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(14f, preferredHeight);

            var slider = go.GetComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRt;
            slider.targetGraphic = handle.GetComponent<UnityEngine.UI.Image>();
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.wholeNumbers = wholeNumbers;
            slider.value = initialValue;

            if (onValueChanged != null)
            {
                slider.onValueChanged.AddListener(v => onValueChanged(v));
            }

            return slider;
        }

        /// <summary>
        /// 按 ugui-scrollview-setup.md 规范创建 ScrollView：
        /// ScrollRect 挂根，Viewport 挂透明 Image + RectMask2D，Content 挂 VerticalLayoutGroup + ContentSizeFitter(PreferredSize)。
        /// </summary>
        public static RectTransform CreateVerticalScrollView(
            Transform parent,
            string name,
            out UnityEngine.UI.ScrollRect scrollRect,
            float spacing = 6f,
            int padding = 6)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.ScrollRect), typeof(UnityEngine.UI.LayoutElement));
            root.transform.SetParent(parent, false);
            var rootLe = root.GetComponent<UnityEngine.UI.LayoutElement>();
            rootLe.flexibleHeight = 1f;
            rootLe.flexibleWidth = 1f;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.RectMask2D));
            viewport.transform.SetParent(root.transform, false);
            StretchFill(viewport.GetComponent<RectTransform>());
            var vpImg = viewport.GetComponent<UnityEngine.UI.Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f); // 透明但保留 raycastTarget 接收滚轮/拖拽
            vpImg.raycastTarget = true;

            var content = new GameObject("Content", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            var vlg = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(padding, padding, padding, padding);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = content.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scrollRect = root.GetComponent<UnityEngine.UI.ScrollRect>();
            scrollRect.viewport = viewport.GetComponent<RectTransform>();
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            return contentRt;
        }

        public static GameObject CreateHorizontalRow(Transform parent, string name, float spacing = 6f, float height = 30f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);
            var hlg = go.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            return go;
        }

        public static GameObject CreateSectionCard(Transform parent, string title, out Transform contentTransform)
        {
            var card = CreatePanel(parent, $"Section_{title}", WorkbenchTheme.CardBg, raycastTarget: true);
            var vlg = card.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(8, 8, 6, 8);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var header = CreateText(card.transform, "Title", title, WorkbenchTheme.FontLabel, WorkbenchTheme.TextHighlight, TextAnchor.MiddleLeft, FontStyle.Bold);
            var headerLe = header.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            headerLe.minHeight = 22f;
            headerLe.preferredHeight = 22f;

            contentTransform = card.transform;
            return card;
        }

        public static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }

        public static void StretchFill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
