using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The exact words of a message, found where they are on screen: on the phone, a monitor or the case sheet, whichever
/// text shows them. Lets a clue be circled in the message itself. It only reads; nothing about the text changes.
/// </summary>
public class EvidenceWords
{
    readonly RectTransform evidence;
    readonly TMP_Text text;
    readonly int first, last;
    static readonly Vector3[] corners = new Vector3[4];

    EvidenceWords(RectTransform evidence, TMP_Text text, int first, int length)
    {
        this.evidence = evidence;
        this.text = text;
        this.first = first;
        last = first + length - 1;
    }

    /// <summary>The words are dark ink on a light surface (phone, white case sheet).</summary>
    public bool OnLight
    {
        get
        {
            Color c = text != null ? text.color : Color.white;
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b < 0.35f;
        }
    }

    /// <summary>Finds <paramref name="phrase"/> in the texts showing inside <paramref name="evidence"/> (null = not on screen).</summary>
    public static EvidenceWords Find(RectTransform evidence, string phrase)
    {
        if (evidence == null || string.IsNullOrEmpty(phrase)) return null;
        var read = new StringBuilder();
        var lines = new List<Rect>();
        foreach (var t in evidence.GetComponentsInChildren<TMP_Text>())
        {
            if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
            var info = t.textInfo;
            if (info == null || info.characterCount == 0) { t.ForceMeshUpdate(); info = t.textInfo; }
            read.Clear();
            for (int i = 0; i < info.characterCount; i++) read.Append(info.characterInfo[i].character);   // what is shown, without tags
            int at = read.ToString().IndexOf(phrase, StringComparison.Ordinal);
            if (at < 0) continue;
            var words = new EvidenceWords(evidence, t, at, phrase.Length);
            if (words.TryGet(lines)) return words;
        }
        return null;
    }

    /// <summary>The screen area (pixels) of the words now, one rectangle per line of text. False = not visible.</summary>
    public bool TryGet(List<Rect> lines)
    {
        lines.Clear();
        if (text == null || !text.isActiveAndEnabled || evidence == null || !MessageInvestigation.ScreenRect(evidence, out var shown)) return false;
        var canvas = text.canvas;
        if (canvas == null) return false;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        var info = text.textInfo;
        int line = -1;
        float left = 0f, right = 0f;
        for (int i = first; i <= last && i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible) continue;
            if (c.lineNumber != line)
            {
                Add(line, left, right);
                line = c.lineNumber;
                left = c.bottomLeft.x;
            }
            right = c.topRight.x;
        }
        Add(line, left, right);
        return lines.Count > 0;

        void Add(int number, float x0, float x1)
        {
            if (number < 0 || number >= info.lineInfo.Length) return;
            var l = info.lineInfo[number];
            corners[0] = new Vector3(x0, l.descender); corners[1] = new Vector3(x0, l.ascender);
            corners[2] = new Vector3(x1, l.ascender); corners[3] = new Vector3(x1, l.descender);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var corner in corners)
            {
                Vector2 s = RectTransformUtility.WorldToScreenPoint(cam, text.transform.TransformPoint(corner));
                min = Vector2.Min(min, s);
                max = Vector2.Max(max, s);
            }
            var r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            if (shown.Contains(r.center)) lines.Add(r);   // not scrolled or clipped away
        }
    }
}
