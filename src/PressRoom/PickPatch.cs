using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine.UIElements;

namespace FM27MediaMod
{
    // the answer you clicked: SI's own button tells us, so we keep the exact words
    [HarmonyPatch(typeof(SI.Bindable.SIButton), "SIButton_Clicked")]
    static class PickPatch
    {
        internal static void Take(VisualElement b, string how)
        {
            try
            {
                VisualElement x = b; bool answer = false;
                for (int i = 0; i < 8 && x != null; i++, x = x.parent) if (x.name == "SpeakToMeetingAnswerActionButton") { answer = true; break; }
                if (!answer) return;
                string best = null; Longest(b, ref best, 0);
                if (best == null) return;
                PressRoom.Picked = best; PressRoom.PickedAt = DateTime.Now; PressRoom.PickedGroup = null;
                Reactions.Clicked(b);   // 0.13.9: the chat screen, for the reaction scan
                // the label of the group the option sits in (Desperate, Keen, Agree, Threaten...)
                string how2 = "nested";
                VisualElement g = b;
                for (int i = 0; i < 40 && g != null; i++, g = g.parent) if (g.name == "SpeakToOptionalActionButton") break;
                if (g != null && g.name == "SpeakToOptionalActionButton") { var t = FindNamed(g, "GroupTitle", 0); if (t != null) PressRoom.PickedGroup = PressRoom.Visible(t.text ?? "").Trim(); }
                if (string.IsNullOrEmpty(PressRoom.PickedGroup)) { how2 = "layout"; PressRoom.PickedGroup = GroupByLayout(b); }
                if (string.IsNullOrEmpty(PressRoom.PickedGroup))
                {
                    how2 = "none";
                    var chain = new System.Text.StringBuilder(); VisualElement x2 = b;
                    for (int i = 0; i < 40 && x2 != null; i++, x2 = x2.parent) chain.Append(string.IsNullOrEmpty(x2.name) ? "_" : x2.name).Append('<');
                    PressRoom.W("pick", "group not found", chain.ToString());
                }
                PressRoom.W("pick", how2 + " " + (PressRoom.PickedGroup ?? ""), PressRoom.Visible(best));
            }
            catch (Exception e) { PressRoom.Fail("pick " + how, e); }
        }
        // the group heading nearest above the option you clicked, inside the same answer panel
        static string GroupByLayout(VisualElement b)
        {
            VisualElement root = b;
            for (int i = 0; i < 60 && root != null; i++, root = root.parent) if (root.name == "NewsResponseOptionalButtons") break;
            if (root == null || root.name != "NewsResponseOptionalButtons") return null;
            var titles = new List<TextElement>(); CollectNamed(root, "GroupTitle", titles, 0);
            var bb = b.worldBound; float cy = bb.y + bb.height / 2f;
            if (float.IsNaN(cy) || bb.height <= 0) return null;
            TextElement best = null; float bestY = float.MinValue, bestDx = float.MaxValue;
            foreach (var t in titles)
            {
                var tb = t.worldBound;
                if (float.IsNaN(tb.y) || tb.height <= 0 || tb.y + tb.height > cy + 1f) continue;
                float dx = Math.Abs((tb.x + tb.width / 2f) - (bb.x + bb.width / 2f));
                bool overlaps = tb.x < bb.x + bb.width && bb.x < tb.x + tb.width;
                if (overlaps) dx = 0;
                if (tb.y > bestY + 2f || (Math.Abs(tb.y - bestY) <= 2f && dx < bestDx)) { best = t; bestY = tb.y; bestDx = dx; }
            }
            return best == null ? null : PressRoom.Visible(best.text ?? "").Trim();
        }
        static void CollectNamed(VisualElement e, string name, List<TextElement> into, int depth)
        {
            if (e == null || depth > 30 || into.Count > 40) return;
            if (e.name == name) { var te = e.TryCast<TextElement>(); if (te != null) { into.Add(te); return; } }
            for (int i = 0; i < e.childCount; i++) CollectNamed(e.ElementAt(i), name, into, depth + 1);
        }

        static TextElement FindNamed(VisualElement e, string name, int depth)
        {
            if (e == null || depth > 8) return null;
            if (e.name == name) { var te = e.TryCast<TextElement>(); if (te != null) return te; }
            for (int i = 0; i < e.childCount; i++) { var r = FindNamed(e.ElementAt(i), name, depth + 1); if (r != null) return r; }
            return null;
        }

        static void Longest(VisualElement e, ref string best, int depth)
        {
            if (e == null || depth > 10) return;
            var te = e.TryCast<TextElement>();
            if (te != null)
            {
                var t = DialogueLocale.Original(te.Pointer, te.text ?? "", out _);
                var v = PressRoom.Visible(t).Trim();
                if (v.Length > 3 && v != "Advice" && v != "Promise" && (best == null || v.Length > PressRoom.Visible(best).Trim().Length)) best = t;
            }
            for (int i = 0; i < e.childCount; i++) Longest(e.ElementAt(i), ref best, depth + 1);
        }
        static void Prefix(SI.Bindable.SIButton __instance) { Take(__instance, "click"); }
    }
}
