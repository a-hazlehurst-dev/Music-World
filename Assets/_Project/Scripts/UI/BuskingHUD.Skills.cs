using MusicWorld.Core;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>Skills the player sets off: their buttons in a set, the news of a new one, and the profile and set summary.</summary>
    public partial class BuskingHUD
    {
        const float SkillButtonH = 88f;

        /// <summary>
        /// Bottom left, during a set: a button for each skill the hero has, with its key, how good they are at it and a
        /// bar that fills as it recharges. Returns the y above them.
        /// </summary>
        float DrawSkillButtons(float bottom, float maxWidth)
        {
            const float x = 24, gap = 8;
            float w = Mathf.Min(290f, maxWidth - x), y = bottom;
            Color c = Genres.ColorOf(_busker.CurrentGenre);
            foreach (var def in HeroSkillDef.All)
            {
                if (!Career.HasSkill(def)) continue;
                y -= SkillButtonH;
                var r = new Rect(x, y, w, SkillButtonH);
                float left = _busker.SkillSecondsLeft(def.Id);
                bool playing = _busker.UsingSkill(def.Id), ready = _busker.CanUseSkill(def.Id);
                if (ready) Pill(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), Palette.Cream);
                if (Button(r, "", ready ? c : Disabled, ready)) _busker.UseSkill(def.Id);

                float cx = r.x + 18, cw = r.width - 36;
                GUI.Label(new Rect(cx, r.y + 6, cw, 32), $"<size=22><b>{def.Name}</b></size>", _text);
                _smallRight ??= new GUIStyle(_small) { alignment = TextAnchor.UpperRight };
                _smallRight.fontSize = _small.fontSize;
                GUI.Label(new Rect(cx, r.y + 10, cw, 26), $"<b>{def.KeyName}</b>", _smallRight);
                GUI.Label(new Rect(cx, r.y + 36, cw, 26), $"skill {Career.SkillShown(def.Id)}", _small);
                GUI.Label(new Rect(cx, r.y + 36, cw, 26), playing ? "playing..." : left > 0f ? $"{Mathf.CeilToInt(left)}s" : ready ? "<b>READY</b>" : "nobody near", _smallRight);
                var bar = new Rect(cx, r.yMax - 22, cw, 10);
                Pill(bar, Palette.Cream);
                FillBar(bar, playing ? 0f : 1f - left / def.Recharge, Color.Lerp(c, Palette.Ink, 0.35f));
                y -= gap;
            }
            return y;
        }

        // ---- News of a new skill ----

        static readonly Vector2 NewSkillSize = new Vector2(720f, 176f);
        /// <summary>In the middle, or just right of the last-set card when that's up.</summary>
        Rect NewSkillCard => new Rect(Mathf.Min(_w - NewSkillSize.x - 10f, Mathf.Max((_w - NewSkillSize.x) / 2f, _summaryCard.width > 0f ? _summaryCard.xMax + 24f : 0f)),
            250f, NewSkillSize.x, NewSkillSize.y);
        static Rect NewSkillOk(Rect card) => new Rect(card.xMax - 24 - 120, card.y + 16, 120, 44);

        /// <summary>The hero has learned a skill and the player hasn't been told: between sets, once nothing else is going on.</summary>
        bool NewSkillUp => Career.NewSkill != null && !_session.IsPlaying && _session.CurrentPhase != BuskingSession.Phase.ChooseStyle &&
            _session.CurrentPhase != BuskingSession.Phase.Prep && !PopupOpen && !_optionsOpen && !_newspaperOpen && !Passing && !Travelling;

        /// <summary>Checked before the screen underneath is drawn, so the map and buttons behind the card don't take its clicks.</summary>
        void ClickNewSkill()
        {
            if (!NewSkillUp || (Event.current.type != EventType.MouseDown && Event.current.type != EventType.ScrollWheel)) return;
            var card = NewSkillCard;
            if (!card.Contains(Event.current.mousePosition)) return;
            if (Event.current.type == EventType.MouseDown && NewSkillOk(card).Contains(Event.current.mousePosition))
                Career.ToldAboutSkill(Career.NewSkill.Id);
            Event.current.Use();
        }

        void DrawNewSkill()
        {
            if (!NewSkillUp) return;
            var def = Career.NewSkill;
            var card = NewSkillCard;
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.ReadableFill(Palette.Butter, Palette.UiText));
            float x = card.x + 28, w = card.width - 56;
            GUI.Label(new Rect(x, card.y + 16, w - 140, 44), $"<size=28><b>New skill: {def.Name}</b></size>", _text);
            GUI.Label(new Rect(x, card.y + 68, w, 30), $"It's {def.Description}.", _small);
            GUI.Label(new Rect(x, card.y + 98, w, 30), $"During a set, click its button or press <b>{def.KeyName}</b>. It then takes {def.Recharge:0} seconds to recharge.", _small);
            GUI.Label(new Rect(x, card.y + 128, w, 30), Career.Skill(def.Id) <= Career.StartingSkill ? "You're terrible at it for now, but you get better each time you use it." : "You get better each time you use it.", _small);
            Button(NewSkillOk(card), "OK", ButtonTeal, true); // (the click itself is handled in ClickNewSkill)
        }

        /// <summary>Profile: how good the hero is at each skill for their instrument (nothing if it has none). Returns the y below.</summary>
        float DrawProfileSkills(float x, float y, float w)
        {
            bool titled = false;
            foreach (var def in HeroSkillDef.All)
            {
                if (!Career.SkillFits(def)) continue;
                if (!titled) GUI.Label(new Rect(x, y, 160, 34), "<b>Skills</b>", _text);
                titled = true;
                float cx = x + 170;
                GUI.Label(new Rect(cx, y + 4, 110, 30), $"<b>{def.Name}</b>", _small);
                if (Career.HasSkill(def))
                {
                    var bar = new Rect(cx + 110, y + 11, 200, 14);
                    Pill(bar, Card);
                    FillBar(bar, Career.Skill(def.Id) / Career.MaxSkill, Palette.Coral);
                    GUI.Label(new Rect(bar.xMax + 14, y + 4, 44, 30), $"<b>{Career.SkillShown(def.Id)}</b>", _small);
                    GUI.Label(new Rect(bar.xMax + 58, y + 4, x + w - bar.xMax - 58, 30), $"{def.Effect(Career.Skill(def.Id))}   ·   improves with use", _small);
                }
                else GUI.Label(new Rect(cx + 110, y + 4, w - 280, 30), $"you learn it at level {def.Level}", _small);
                y += 40;
            }
            return y;
        }

        // ---- The set summary ----

        float SummarySkillsHeight => _session.SetSkillUses.Count * 34f;

        void DrawSummarySkills(float x, float y, float w)
        {
            foreach (var kv in _session.SetSkillUses)
            {
                GUI.Label(new Rect(x, y, w, 34), $"<b>{HeroSkillDef.For(kv.Key).Name}</b> used {kv.Value.uses} time{(kv.Value.uses == 1 ? "" : "s")}   ·   " +
                    $"skill +{kv.Value.gain:0.#}, now {Career.SkillShown(kv.Key)}", _small);
                y += 34f;
            }
        }
    }
}
