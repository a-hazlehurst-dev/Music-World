using System;
using System.Collections.Generic;
using MusicWorld.Music;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MusicWorld.Core
{
    /// <summary>Skills the player sets off themselves during a set. Saved by number, so add new ones at the end (and to HeroSkillDef.All).</summary>
    public enum HeroSkill
    {
        DrumRoll
    }

    /// <summary>A skill: who learns it and when, its key and how long it takes to recharge.</summary>
    public sealed class HeroSkillDef
    {
        public HeroSkill Id;
        public string Name;
        /// <summary>One line on what it does.</summary>
        public string Description;
        /// <summary>Only heroes who play this learn it.</summary>
        public Instrument Instrument;
        /// <summary>The hero's level that brings it.</summary>
        public int Level;
        public Key Key;
        public string KeyName;
        /// <summary>Seconds of a set before it can be used again.</summary>
        public float Recharge;
        /// <summary>What it's like at a value (0..100), e.g. "19% of bombs land clean".</summary>
        public Func<float, string> Effect;

        public static readonly HeroSkillDef[] All =
        {
            new HeroSkillDef
            {
                Id = HeroSkill.DrumRoll, Name = "Drum Roll", Instrument = Instrument.Drums, Level = 2,
                Key = Key.Space, KeyName = "Space", Recharge = 15f,
                Description = "a roll that throws 4 small bombs at one person",
                Effect = v => $"{Career.RollCleanChanceAt(v) * 100f:0}% of bombs on target, each {Career.RollBombDamageAt(v) * 100f:0}% of a normal hit"
            },
        };

        public static HeroSkillDef For(HeroSkill id) => Array.Find(All, d => d.Id == id);
    }

    /// <summary>
    /// The hero's skills. Reaching a level brings one, and the hero starts out terrible at it: each has its own value,
    /// 0..100, that only goes up by using it.
    /// </summary>
    public static partial class Career
    {
        public const float StartingSkill = 5f, MaxSkill = 100f;

        static readonly float[] SkillValues = NewSkills();
        static readonly HashSet<HeroSkill> SkillsTold = new HashSet<HeroSkill>();

        static float[] NewSkills()
        {
            var values = new float[Enum.GetValues(typeof(HeroSkill)).Length];
            for (int i = 0; i < values.Length; i++) values[i] = StartingSkill;
            return values;
        }

        /// <summary>How good the hero is at it, 0..100.</summary>
        public static float Skill(HeroSkill id) => SkillValues[(int)id];
        public static int SkillShown(HeroSkill id) => Mathf.FloorToInt(Skill(id));

        /// <summary>For the hero's instrument, whether they've learned it yet or not.</summary>
        public static bool SkillFits(HeroSkillDef def) => def.Instrument == Instrument;
        /// <summary>Learned: it comes with the hero's level, so nothing about it needs saving.</summary>
        public static bool HasSkill(HeroSkillDef def) => SkillFits(def) && HeroLevel >= def.Level;

        /// <summary>What the next use adds: 1.5 at first, down to 0.4 near the top. About 40 uses to 50 and 115 to 100.</summary>
        public static float SkillGain(HeroSkill id) => SkillGainAt(Skill(id));
        public static float SkillGainAt(float value) => Mathf.Min(MaxSkill - value, 1.5f - 0.011f * value);

        /// <summary>Used once: a little better at it. Returns how much.</summary>
        public static float PractiseSkill(HeroSkill id)
        {
            float gain = SkillGain(id);
            SkillValues[(int)id] += gain;
            return gain;
        }

        /// <summary>A skill the hero has learned and the player hasn't been told about yet (null: none).</summary>
        public static HeroSkillDef NewSkill => Array.Find(HeroSkillDef.All, d => HasSkill(d) && !SkillsTold.Contains(d.Id));
        public static void ToldAboutSkill(HeroSkill id) => SkillsTold.Add(id);

        // ---- Drum Roll ----

        public const int RollBombs = 4;
        /// <summary>The chance each bomb goes where it should: 19% for a beginner, all of them at 100. The rest are fumbled.</summary>
        public static float RollCleanChanceAt(float value) => 0.15f + 0.85f * value / MaxSkill;
        /// <summary>Each bomb's share of a normal hit: 21% for a beginner, 45% at 100. A fumbled one does half of that.</summary>
        public static float RollBombDamageAt(float value) => 0.2f + 0.25f * value / MaxSkill;
        public const float RollFumbleDamage = 0.5f;
        /// <summary>How uneven the strokes and throws are: 1 is all over the place, 0 is perfectly even.</summary>
        public static float RollSloppinessAt(float value) => 1f - value / MaxSkill;

        static void ResetSkills()
        {
            for (int i = 0; i < SkillValues.Length; i++) SkillValues[i] = StartingSkill;
            SkillsTold.Clear();
        }

        /// <summary>Test mode: every skill at 100.</summary>
        static void MaxSkills()
        {
            for (int i = 0; i < SkillValues.Length; i++) SkillValues[i] = MaxSkill;
        }

        static void SaveSkills(SaveData d)
        {
            d.Skills.AddRange(SkillValues);
            foreach (var id in SkillsTold) d.SkillsTold.Add((int)id);
        }

        /// <summary>A skill added to the game since the save starts at the beginning.</summary>
        static void LoadSkills(SaveData d)
        {
            ResetSkills();
            if (d.Skills != null)
                for (int i = 0; i < Mathf.Min(d.Skills.Count, SkillValues.Length); i++) SkillValues[i] = Mathf.Clamp(d.Skills[i], 0f, MaxSkill);
            if (d.SkillsTold != null)
                foreach (int id in d.SkillsTold) SkillsTold.Add((HeroSkill)id);
        }
    }
}
