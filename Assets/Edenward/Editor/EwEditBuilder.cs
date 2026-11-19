using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes edit mode for the desktop display: an
/// outline and a name chip for each of the five parts, the bar along the top with the presets, and
/// the part menu, laid out as on the design canvas's Edit mode artboard. EwHudEdit runs it.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>The outline edit mode draws round a part, with the part's name on a chip above it.</summary>
    private static void EditFrame(HudParts parts, int index, RectTransform layer, Font font, Sprite white, float x, float y, float w, float h, string name)
    {
        RectTransform frame = Group("EditFrame", layer, new Vector2(0f, 1f), Vector2.zero, layer.sizeDelta);
        Box("Fill", frame, white, x, y, w, h, new Color(0.957f, 0.925f, 0.863f, 0.07f));
        parts.editEdges[index * 4] = Box("Top", frame, white, x, y, w, 2f, Cream);
        parts.editEdges[index * 4 + 1] = Box("Bottom", frame, white, x, y + h - 2f, w, 2f, Cream);
        parts.editEdges[index * 4 + 2] = Box("Left", frame, white, x, y, 2f, h, Cream);
        parts.editEdges[index * 4 + 3] = Box("Right", frame, white, x + w - 2f, y, 2f, h, Cream);
        float chipW = 140f + name.Length * 10f;
        // the chip sits above its part, except under the action bar, which would put it on the health bar
        Image chip = Box("Chip", frame, white, x, index == 1 || index == 5 ? y + h + 2f : y - 28f, chipW, 24f, Cream);
        parts.editLabels[index] = Plain("Name", chip.transform, font, 8f, 0f, chipW - 12f, 26f, 16, TextAnchor.MiddleLeft, Ink);
        parts.editLabels[index].text = name;
        parts.editFrames[index] = frame.gameObject;
        frame.gameObject.SetActive(false);
    }

    /// <summary>A button of edit mode: an edge, a face and its words. Kept with its kind and number for EwHudEdit.</summary>
    private static Image EditButton(HudParts parts, Transform parent, Font font, Sprite white, float x, float y, float w, float h, string words,
        Color face, Color ink, int kind, int value, out Text text)
    {
        Image edge = Box("Button", parent, white, x, y, w, h, kind == EwHudEdit.KindDone ? ChargeGold : Ink3);
        Image back = Box("Face", edge.transform, white, 2f, 2f, w - 4f, h - 4f, face);
        text = Plain("Words", edge.transform, font, 0f, 0f, w, h + 2f, 20, TextAnchor.MiddleCenter, ink);
        text.text = words;
        parts.editHot.Add(edge.rectTransform);
        parts.editKinds.Add(kind);
        parts.editValues.Add(value);
        return back;
    }

    private static void BuildEditUi(RectTransform canvas, Font font, Sprite white, HudParts parts)
    {
        RectTransform ui = Group("EditUi", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        parts.editRect = ui;
        parts.editUi = ui.gameObject;
        Text unused;

        // the bar along the top
        Box("Bar", ui, white, 0f, 0f, 1920f, 74f, new Color(0.122f, 0.106f, 0.133f, 0.94f));
        Plain("Title", ui, font, 40f, 16f, 400f, 44f, 36, TextAnchor.UpperLeft, Cream).text = "EDIT MODE";
        Plain("PresetWord", ui, font, 960f, 26f, 100f, 24f, 18, TextAnchor.UpperLeft, Mute).text = "PRESET";
        for (int n = 0; n < 3; n++)
        {
            parts.editPresetBacks[n] = EditButton(parts, ui, font, white, 1066f + n * 58f, 14f, 52f, 46f, (n + 1).ToString(), Ink2, Cream,
                EwHudEdit.KindPreset, n, out parts.editPresetTexts[n]);
        }
        EditButton(parts, ui, font, white, 1248f, 14f, 84f, 46f, "SAVE", Ink2, Cream, EwHudEdit.KindSave, 0, out unused);
        EditButton(parts, ui, font, white, 1346f, 14f, 176f, 46f, "RESET LAYOUT", Ink2, Cream, EwHudEdit.KindResetAll, 0, out unused);
        EditButton(parts, ui, font, white, 1786f, 14f, 110f, 46f, "DONE", ChargeGold, Ink, EwHudEdit.KindDone, 0, out unused);
        // the hint sits in the bar, so the space under the bar is free for the raid boss's bar
        Text hint = Plain("Hint", ui, font, 300f, 12f, 640f, 52f, 16, TextAnchor.MiddleLeft, Mute);
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        hint.text = "LOOK AT A PART AND HOLD THE LEFT MOUSE BUTTON TO DRAG IT. CLICK A PART FOR ITS SIZE AND WHETHER IT SHOWS.";
        parts.editHint = hint;

        // VR only: where the display sits, on the body or the head. EwHudEdit hides these on desktop.
        RectTransform layout = Group("Layout", ui, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        Plain("DisplayWord", layout, font, 628f, 26f, 90f, 24f, 18, TextAnchor.UpperLeft, Mute).text = "DISPLAY";
        parts.editLayoutBacks[0] = EditButton(parts, layout, font, white, 722f, 14f, 100f, 46f, "BODY", Cream, Ink, EwHudEdit.KindLayout, 0, out parts.editLayoutTexts[0]);
        parts.editLayoutBacks[1] = EditButton(parts, layout, font, white, 830f, 14f, 100f, 46f, "HEAD", Ink2, Cream, EwHudEdit.KindLayout, 2, out parts.editLayoutTexts[1]);
        parts.editLayoutButtons = layout.gameObject;

        // the part menu, which EwHudEdit stands beside the chosen part; placed by its top left corner
        RectTransform menu = Group("Menu", ui, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(372f, 220f));
        menu.pivot = new Vector2(0f, 1f);
        Box("Edge", menu, white, 0f, 0f, 372f, 220f, Cream);
        Box("Back", menu, white, 2f, 2f, 368f, 216f, Ink2);
        parts.editMenuTitle = Plain("Title", menu, font, 16f, 14f, 340f, 30f, 24, TextAnchor.UpperLeft, Cream);
        Plain("SizeWord", menu, font, 16f, 69f, 92f, 24f, 18, TextAnchor.UpperLeft, Mute).text = "SIZE";
        parts.editSmallerBack = EditButton(parts, menu, font, white, 108f, 56f, 52f, 44f, "-", Ink2, Cream, EwHudEdit.KindSmaller, 0, out unused);
        parts.editSizeText = Plain("Size", menu, font, 168f, 56f, 128f, 46f, 22, TextAnchor.MiddleCenter, Cream);
        parts.editLargerBack = EditButton(parts, menu, font, white, 304f, 56f, 52f, 44f, "+", Ink2, Cream, EwHudEdit.KindLarger, 0, out unused);
        Plain("ShowWord", menu, font, 16f, 121f, 92f, 24f, 18, TextAnchor.UpperLeft, Mute).text = "SHOW";
        parts.editShownBack = EditButton(parts, menu, font, white, 108f, 108f, 122f, 44f, "SHOWN", Cream, Ink, EwHudEdit.KindShown, 0, out parts.editShownText);
        parts.editHiddenBack = EditButton(parts, menu, font, white, 234f, 108f, 122f, 44f, "HIDDEN", Ink2, Cream, EwHudEdit.KindHidden, 0, out parts.editHiddenText);
        EditButton(parts, menu, font, white, 16f, 160f, 340f, 44f, "RESET THIS PART", Ink2, Cream, EwHudEdit.KindResetPart, 0, out unused);
        parts.editMenu = menu.gameObject;
        menu.gameObject.SetActive(false);

        // VR: the dot where the main hand points, over everything else in edit mode
        RectTransform dot = Group("PointerDot", ui, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
        Sprite disc = UiSprite("EwUi_disc");
        Box("Ring", dot, disc, -3f, -3f, 24f, 24f, Ink);
        Box("Dot", dot, disc, 0f, 0f, 18f, 18f, Cream);
        parts.editPointerDot = dot;
        dot.gameObject.SetActive(false);
        ui.gameObject.SetActive(false);
    }

    /// <summary>Adds edit mode's script, on its own object so it runs while its bar is hidden.</summary>
    private static EwHudEdit WireEdit(Transform root, HudParts parts, EwCombat combat, EwHud ui)
    {
        EwProgramAssets.Ensure(typeof(EwHudEdit));
        GameObject go = new GameObject("HudEdit");
        go.transform.SetParent(root, false);
        EwHudEdit edit = go.AddUdonSharpComponent<EwHudEdit>();
        edit.combat = combat;
        edit.ui = ui;
        edit.canvasRect = parts.canvasRect;
        edit.editUi = parts.editUi;
        edit.editRect = parts.editRect;
        edit.parts = parts.editParts;
        edit.partHalf = parts.editHalf;
        edit.partNames = parts.editNames;
        edit.partFrames = parts.editFrames;
        edit.partEdges = parts.editEdges;
        edit.partLabels = parts.editLabels;
        edit.hotSpots = parts.editHot.ToArray();
        edit.hotKinds = parts.editKinds.ToArray();
        edit.hotValues = parts.editValues.ToArray();
        edit.menu = parts.editMenu;
        edit.menuTitle = parts.editMenuTitle;
        edit.sizeText = parts.editSizeText;
        edit.smallerBack = parts.editSmallerBack;
        edit.largerBack = parts.editLargerBack;
        edit.shownBack = parts.editShownBack;
        edit.shownText = parts.editShownText;
        edit.hiddenBack = parts.editHiddenBack;
        edit.hiddenText = parts.editHiddenText;
        edit.presetBacks = parts.editPresetBacks;
        edit.presetTexts = parts.editPresetTexts;
        edit.hintText = parts.editHint;
        edit.pointerDot = parts.editPointerDot;
        edit.layoutButtons = parts.editLayoutButtons;
        edit.layoutBacks = parts.editLayoutBacks;
        edit.layoutTexts = parts.editLayoutTexts;
        EditorUtility.SetDirty(edit);
        return edit;
    }
}
