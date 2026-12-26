using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The taste card: during a set, what the person under the mouse (or the one you've clicked on) thinks of each style.</summary>
    public partial class BuskingHUD
    {
        static readonly Color TasteGold = new Color(1f, 0.78f, 0.1f), TasteBlack = new Color(0.13f, 0.13f, 0.17f), TasteGrey = new Color(0.62f, 0.64f, 0.68f);

        GUIStyle _tasteValue;

        /// <summary>Just the one card, however many people are about.</summary>
        void DrawTasteCard()
        {
            if (NothingToDraw || _cam == null) return;
            var mouse = Event.current.mousePosition;
            var world = _cam.ScreenToWorldPoint(new Vector3(mouse.x * _scale, Screen.height - mouse.y * _scale, -_cam.transform.position.z));
            var person = PasserBy.At(world);
            if (person == null) person = _busker.Focus;
            if (person == null) return;

            const float width = 268f, pad = 16f, rowH = 28f;
            float height = pad * 2f + 32f + (person.TasteKnown ? rowH * Genres.All.Length : rowH);
            // Beside them, on whichever side has room, and clear of the bars along the top and bottom.
            var at = _cam.WorldToScreenPoint(person.transform.position + Vector3.up * 0.7f);
            float x = at.x / _scale, y = (Screen.height - at.y) / _scale;
            var box = new Rect(x + 64f + width < _w - 8f ? x + 64f : x - 64f - width, Mathf.Clamp(y - height / 2f, 120f, _h - 190f - height), width, height);
            Pill(new Rect(box.x + 3f, box.y + 5f, box.width, box.height), new Color(0.24f, 0.26f, 0.34f, 0.25f));
            Pill(box, Palette.Cream);
            float left = box.x + pad, w = box.width - pad * 2f, top = box.y + pad;
            // (A stranger's name isn't known; a fan's is.)
            string who = person.IsOfficer ? "Police officer" : person.IsReporter ? "Reporter" : person.IsFan ? person.Profile.Name : "Passer-by";
            GUI.Label(new Rect(left, top, w, 26f), $"<b>{who}</b>{(person.Level > 0 ? $"  Lv {person.Level}" : "")}", _small);
            top += 32f;
            if (!person.TasteKnown)
            {
                GUI.Label(new Rect(left, top, w, rowH), "<size=16>Play to them to see their taste</size>", _small);
                return;
            }
            foreach (var g in Genres.All)
            {
                DrawTasteMeter(new Rect(left, top, w, rowH), g, person.Taste, _busker.CurrentGenre == g);
                top += rowH;
            }
        }

        /// <summary>A style's name, a bar with marks at 30 and 70, and the value: gold when they like it, black when they don't, as
        /// their border is.</summary>
        void DrawTasteMeter(Rect r, Genre genre, Taste taste, bool playing)
        {
            _tasteValue ??= new GUIStyle(_small) { alignment = TextAnchor.MiddleRight };
            var opinion = taste.Of(genre);
            GUI.Label(new Rect(r.x, r.y, 64f, r.height), playing ? $"<b>{genre}</b>" : $"{genre}", _small);
            var bar = new Rect(r.x + 68f, r.y + r.height / 2f - 6f, r.width - 68f - 40f, 12f);
            Pill(bar, Card);
            FillBar(bar, taste[genre] / Taste.Max, opinion == Opinion.Likes ? TasteGold : opinion == Opinion.Dislikes ? TasteBlack : TasteGrey);
            TasteMark(bar, Taste.DislikesBelow);
            TasteMark(bar, Taste.LikesAbove);
            GUI.Label(new Rect(bar.xMax + 4f, r.y, 36f, r.height), playing ? $"<b>{taste[genre]:0}</b>" : $"{taste[genre]:0}", _tasteValue);
        }

        void TasteMark(Rect bar, float value) =>
            Line(new Rect(bar.x + bar.width * value / Taste.Max - 1f, bar.y - 2f, 2f, bar.height + 4f), Palette.UiTextSoft);

        /// <summary>"likes Folk and Blues", for the list of a venue's fans.</summary>
        static string LikesText(FanRecord fan)
        {
            var liked = Taste.Of(fan).Liked;
            return liked.Count == 0 ? "easy-going" : "likes " + string.Join(", ", liked);
        }
    }
}
