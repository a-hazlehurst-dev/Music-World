using System.Linq;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The songwriting page at home, and how the busker's songs show up around a set.</summary>
    public partial class BuskingHUD
    {
        bool _songsOpen;
        string _songName = "";
        Genre _songStyle;
        SongMood _songMood;
        bool _songNameTyped;   // the player typed this name, so changing the style or mood doesn't replace it
        string _songNote = ""; // how the last bit of writing went
        Vector2 _songScroll;

        void OpenSongs()
        {
            _songsOpen = true;
            _songNote = "";
            _songScroll = Vector2.zero;
            _songStyle = _busker.CurrentGenre;
            NewSongName();
        }

        void CloseSongs()
        {
            _songsOpen = false;
            GUIUtility.keyboardControl = 0;
        }

        void NewSongName()
        {
            _songName = Career.SuggestSongName(_songStyle, _songMood);
            _songNameTyped = false;
            GUIUtility.keyboardControl = 0; // (a focused text field would keep showing the old name)
        }

        /// <summary>Home's Songs page: write a new song at the top, and every song so far below.</summary>
        void DrawSongs()
        {
            var panel = Panel(1120, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;
            GUI.Label(new Rect(x, y, w, 56), "Your songs", _title);
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Back", Card, true))
            {
                CloseSongs();
                return;
            }
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), $"<b>{GameClock.DateText}, {GameClock.TimeText}</b>   ·   Energy {Career.EnergyShown}/{Career.MaxEnergy:0}   ·   Food {Career.FullnessShown}/{Career.MaxFullness:0}   ·   Sleepiness {Career.SleepinessShown}   ·   Health {Career.HealthShown}", _text);
            y += 42;

            float writeH = 384f + (Career.SongConditionPenalty > 0f ? SongConditionH : 0f);
            DrawWriteSong(new Rect(x, y, w, writeH));
            y += writeH + 16f;

            GUI.Label(new Rect(x, y, w, 30), _songNote != "" ? _songNote
                : "Win people over while a song is playing and it gets better known. Some songs catch on far more than others.", _small);
            y += 38;
            DrawSongList(new Rect(x, y, w, panel.yMax - 28 - y));
        }

        const float SongConditionH = 32f;

        void DrawWriteSong(Rect card)
        {
            Pill(card, Card);
            float x = card.x + 24, w = card.width - 48, y = card.y + 18;
            const float labelW = 90f, gap = 12f;
            float fx = x + labelW, fw = w - labelW;

            GUI.Label(new Rect(x, y, labelW, 50), "<b>Name</b>", _text);
            Pill(new Rect(fx, y, fw - 200 - gap, 50), Palette.Cream);
            string typed = GUI.TextField(new Rect(fx + 18, y, fw - 200 - gap - 36, 50), _songName, Career.MaxSongNameLength, _field);
            if (typed != _songName)
            {
                _songName = typed;
                _songNameTyped = true;
            }
            if (Button(new Rect(card.xMax - 24 - 200, y, 200, 50), "New idea", Palette.Butter, true)) NewSongName();
            y += 64;

            GUI.Label(new Rect(x, y, labelW, 54), "<b>Style</b>", _text);
            float bw = (fw - gap * 3) / 4f;
            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                bool known = Career.Knows(g);
                var r = new Rect(fx + i * (bw + gap), y, bw, 54);
                if (ChoiceButton(r, known ? $"{g}  <size=17>Lv {Career.GenreLevel(g)}</size>" : $"{g}  <size=17>not learned</size>", Genres.ColorOf(g), g == _songStyle, known))
                {
                    _songStyle = g;
                    if (!_songNameTyped) NewSongName();
                }
            }
            y += 68;

            GUI.Label(new Rect(x, y, labelW, 60), "<b>Mood</b>", _text);
            for (int i = 0; i < Career.SongMoods.Length; i++)
            {
                var mood = Career.SongMoods[i];
                var (from, to) = Career.MoodHours(mood);
                var r = new Rect(fx + i * (bw + gap), y, bw, 60);
                if (ChoiceButton(r, $"{mood}\n<size=16>best {GameClock.FormatHours(from, to)}</size>", Palette.Lavender, mood == _songMood, true))
                {
                    _songMood = mood;
                    if (!_songNameTyped) NewSongName();
                }
            }
            y += 76;

            // How inspired the hero is, with what writing would use.
            float lift = Career.InspirationQuality;
            SetNeedMeter(new Rect(x, y, w, 44), "Inspiration", Career.Inspiration, Career.InspirationShown, Career.MaxInspiration, Career.WriteSongInspirationNow,
                Career.PlainInspiration, InspirationColour, $"writing uses {Career.WriteSongInspirationNow:0}");
            GUI.Label(new Rect(x, y + 46, w, 26), $"<size=16>Sets raise it, most at a venue you haven't played for {Career.InspirationDays} days. More than {Career.SetsInARowAllowed} in a row at one venue, or a day without a set, lowers it.</size>", _small);
            y += 84;

            // What writing in this condition would cost, so they can eat, rest or sleep first.
            if (Career.SongConditionPenalty > 0f)
            {
                float worse = Career.SongConditionPenalty;
                string most = worse >= Career.SongConditionLimit ? " (the most it can)" : "";
                GUI.Label(new Rect(x, y - 4, w, 28), $"<color={WorseColour}><b>Your condition makes it {worse * 100f:0}% worse{most}:</b></color> " +
                    string.Join(", ", Career.SongConditions().ConvertAll(c => $"{c.name} {c.worse * 100f:0}%")), _small);
                y += SongConditionH;
            }

            var (low, high) = Career.SongQualityRange(_songStyle);
            GUI.Label(new Rect(x, y, w - 380, 54), $"Quality <b>{low} to {high}</b>: +{Career.StyleSongQuality(_songStyle):0.#} {_songStyle}, +{Career.SongwritingQualityAt(Career.Attribute(HeroAttribute.Songwriting)):0.#} songwriting, +{Career.CreativityQualityAt(Career.Attribute(HeroAttribute.Creativity)):0.#} creativity, {(lift < 0f ? "-" : "+")}{Mathf.Abs(lift):0.#} inspiration{(Career.BandSongQuality >= 0.05f ? $", +{Career.BandSongQuality:0.#} your band" : "")}.\n" +
                $"Writing it earns {Career.HeroWriteSongXp:0} hero xp.", _small);
            string why = Career.WhyCantWriteSong(_songName, _songStyle);
            string label = why ?? $"Write it\n<size=16>{Career.WriteSongMinutes / 60} hours  ·  -{Career.WriteSongEnergy:0.#} energy</size>";
            if (Button(new Rect(card.xMax - 24 - 360, y, 360, 58), label, why == null ? Palette.Coral : Disabled, why == null))
            {
                string name = _songName;
                var style = _songStyle;
                var mood = _songMood;
                PassTime(Career.WriteSongMinutes, "Writing", () =>
                {
                    var song = _session.WriteSong(name, style, mood);
                    if (song == null) return;
                    _songNote = $"You wrote <b>{Plain(song.Name)}</b>, quality {song.Quality}. " +
                        (song.InSet ? "It's in your set: play it and see if it catches on." : "Your set is full, so take a song out to make room for it.");
                    _songScroll = Vector2.zero;
                    NewSongName();
                });
            }
        }

        /// <summary>One of a row of choices: the picked one has a dark edge and its full colour.</summary>
        bool ChoiceButton(Rect r, string label, Color color, bool picked, bool enabled)
        {
            if (picked) Pill(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Palette.Ink);
            return Button(r, label, !enabled ? Disabled : picked ? color : Color.Lerp(color, Palette.Cream, 0.6f), enabled) && !picked;
        }

        /// <summary>Every song, newest first: how good, how well known and how well rehearsed it is, whether it's in the set, and working on it.</summary>
        void DrawSongList(Rect view)
        {
            GUI.Label(new Rect(view.x, view.y, view.width, 36), $"<b>In your set: {Career.SongsInSet} of {Career.MaxSongsInSet}</b>", _text);
            view.yMin += 42;
            if (Career.Songs.Count == 0)
            {
                GUI.Label(new Rect(view.x, view.y, view.width, 30), "No songs yet, so your sets are all covers. Write your first one above.", _small);
                return;
            }
            const float rowH = 134f, gap = 10f;
            var content = new Rect(0, 0, view.width - 24, Career.Songs.Count * (rowH + gap) - gap);
            // Clicks only count inside the visible box, not on rows scrolled out of sight.
            bool mouseInView = view.Contains(Event.current.mousePosition);
            _songScroll = GUI.BeginScrollView(view, _songScroll, content, false, false);
            for (int i = 0; i < Career.Songs.Count; i++)
            {
                var song = Career.Songs[Career.Songs.Count - 1 - i];
                var row = new Rect(0, i * (rowH + gap), content.width, rowH);
                Pill(row, Color.Lerp(Genres.ColorOf(song.Style), Palette.Cream, 0.72f));
                const float buttonsW = 380f;
                float tx = row.x + 20, tw = row.width - 40 - buttonsW;
                GUI.Label(new Rect(tx, row.y + 8, tw, 34), $"<b>{Plain(song.Name)}</b>   <size=17>{song.Style}, {song.Feel.ToString().ToLower()}</size>", _text);
                float half = (tw - 20) / 2;
                SongMeter(new Rect(tx, row.y + 44, half, 40), $"Quality {song.Quality}", song.Quality / 100f, Palette.Butter);
                SongMeter(new Rect(tx + half + 20, row.y + 44, half, 40), $"Popularity {song.PopularityShown}   ·   {song.FameName}", song.Popularity / 100f, Palette.Heart);
                SongMeter(new Rect(tx, row.y + 86, tw, 40), $"Rehearsed {song.RehearsedShown}   ·   +{song.RehearsedBonus * 100f:0.#}% to your hits while it plays", song.Rehearsed / 100f, Palette.Leaf);

                bool canAdd = song.InSet || Career.SongsInSet < Career.MaxSongsInSet;
                if (Button(new Rect(row.xMax - 20 - 362, row.y + 12, 362, 48), song.InSet ? "In set" : canAdd ? "Add to set" : "Set is full",
                        song.InSet ? Palette.Leaf : canAdd ? Card : Disabled, canAdd && mouseInView))
                    Career.ToggleInSet(song);

                string why = Career.WhyCantPolish(song);
                if (Button(new Rect(row.xMax - 20 - 175 - 12 - 175, row.y + 70, 175, 52),
                        why ?? $"Polish\n<size=15>{Career.PolishSongMinutes / 60} hours  ·  -{Career.PolishSongEnergy:0.#} energy</size>",
                        why == null ? Palette.Butter : Disabled, why == null && mouseInView))
                    PassTime(Career.PolishSongMinutes, "Polishing", () =>
                    {
                        int gain = _session.PolishSong(song);
                        if (gain > 0) _songNote = $"<b>{Plain(song.Name)}</b> is better for it: quality +{gain}, now {song.Quality}.";
                    });

                string whyNot = Career.WhyCantRehearse(song);
                if (Button(new Rect(row.xMax - 20 - 175, row.y + 70, 175, 52),
                        whyNot ?? $"Rehearse\n<size=15>{Career.RehearseMinutes / 60} hour  ·  -{Career.RehearseEnergy:0.#} energy</size>",
                        whyNot == null ? Palette.Teal : Disabled, whyNot == null && mouseInView))
                    PassTime(Career.RehearseMinutes, "Rehearsing", () =>
                    {
                        float gain = _session.RehearseSong(song);
                        if (gain > 0f) _songNote = $"You know <b>{Plain(song.Name)}</b> better: rehearsed {song.RehearsedShown}, +{song.RehearsedBonus * 100f:0.#}% to your hits while it plays.";
                    });
            }
            GUI.EndScrollView();
        }

        void SongMeter(Rect r, string label, float fill, Color color)
        {
            GUI.Label(new Rect(r.x, r.y, r.width, 22), label, _small);
            var bar = new Rect(r.x, r.y + 25, r.width, 12);
            Pill(bar, Palette.Cream);
            FillBar(bar, fill, color);
        }

        /// <summary>A name the player typed, safe to put in a rich text label (no tags of its own).</summary>
        static string Plain(string name) => name.Replace('<', '(').Replace('>', ')');

        /// <summary>During a set, under the energy and food meters: the song being played and how well known it is.</summary>
        void DrawNowPlaying()
        {
            var song = _session.CurrentSong;
            string text = song != null ? $"Playing <b>{Plain(song.Name)}</b>   ·   popularity {song.PopularityShown}   ·   rehearsed {song.RehearsedShown}"
                : Career.Songs.Count == 0 ? "Playing a cover   ·   write your own songs at home" : "Playing a cover";
            var r = new Rect(InfoLeft, 114, _small.CalcSize(new GUIContent(text)).x + 40, 36);
            Pill(r, song != null ? Palette.ReadableFill(Color.Lerp(Genres.ColorOf(song.Style), Palette.Cream, 0.5f), Palette.UiText) : Palette.Cream);
            GUI.Label(r, text, Centred(_small));
        }

        static readonly Color InspirationBlue = new Color(0.42f, 0.56f, 0.86f);
        /// <summary>Its bar goes coral, like the other needs', once it's low.</summary>
        static Color InspirationColour => InspirationColourAt(Career.Inspiration);
        static Color InspirationColourAt(float value) => value < Career.LowInspiration ? Palette.Coral : InspirationBlue;

        const float SummaryInspirationHeight = 30f;

        void DrawSummaryInspiration(float x, float y, float w)
        {
            int change = Mathf.RoundToInt(_session.SetInspirationChange);
            GUI.Label(new Rect(x, y, w, SummaryInspirationHeight), $"<b>Inspiration</b> {(change > 0 ? "+" : "")}{change}, now {Career.InspirationShown}   ·   <size=16>{_session.SetInspirationWhy}</size>", _small);
        }

        const float SummarySongH = 26f;
        /// <summary>Room the songs played last set need on its summary (a line each).</summary>
        float SummarySongsHeight => _session.SetSongGains.Count == 0 ? 0f : _session.SetSongGains.Count * SummarySongH + 8f;

        void DrawSummarySongs(float x, float y, float w)
        {
            foreach (var kv in _session.SetSongGains.OrderByDescending(kv => kv.Value))
            {
                GUI.Label(new Rect(x, y, w, SummarySongH), $"<b>{Plain(kv.Key.Name)}</b>   popularity +{kv.Value:0.#}, now {kv.Key.PopularityShown}", _small);
                y += SummarySongH;
            }
        }

        /// <summary>For the briefing: which of the busker's songs are in the set.</summary>
        static string SetListNote()
        {
            if (Career.SongsInSet == 0) return "No songs of your own in the set. Write some at home.";
            var styles = Genres.All.Select(g => (g, n: Career.SetSongsFor(g).Count)).Where(s => s.n > 0).Select(s => $"{s.n} {s.g}");
            return $"Your own songs in the set: {string.Join(", ", styles)}.";
        }
    }
}
